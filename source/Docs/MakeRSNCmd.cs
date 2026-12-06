using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BIMPlugins.Bars;
using BIMPlugins.ExtStorage;
using BIMPlugins.Windows;
using BIMPlugins.Windows.RevitServer;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;

namespace BIMPlugins.Docs
{
    /// <summary>
    /// Writes the structure of projects on Revit Server, which the Revit Server pickers of BIMPlugins.Windows read:
    /// the servers of each version are taken from RSN.ini, their folders and models from the Revit Server REST API.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public class MakeRSNCmd : IExternalCommand
    {
        private const string Title = "Создать структуру";

        // Servers written here are used for their version instead of those of RSN.ini, for example
        // ["2024"] = ["srv4", "extrevit3"]. With none written, every version takes its servers from RSN.ini.
        private static readonly Dictionary<string, string[]> CodeServers = new()
        {
        };

        // RSN.ini of each installed version of Revit Server: the servers the "Open" dialog of Revit shows.
        private static readonly string RevitServerFolder =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Autodesk");

        private static readonly Regex RevitServerVersion = new(@"^Revit Server (\d{4})$");

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            // Whatever goes wrong is told; it must not reach Revit, which closes on an exception it does not expect.
            try
            {
                return MakeStructure();
            }
            catch (Exception ex)
            {
                MessageDialog.Show($"Структура не создана: {ex.Message}", Title, icon: MessageIcon.Error);
                return Result.Failed;
            }
        }

        private static Result MakeStructure()
        {
            var serversByVersion = GetServers();
            if (serversByVersion.Count == 0)
            {
                MessageDialog.Show($"Не найдено ни одного RSN.ini в {RevitServerFolder}\\Revit Server <версия>\\Config.", Title, icon: MessageIcon.Warning);
                return Result.Cancelled;
            }

            var servers = serversByVersion
                .OrderBy(v => v.Key)
                .SelectMany(v => v.Value.Select((server, order) => (Version: v.Key, Server: server, Order: order)))
                .ToList();

            // All the versions and servers are read at the same time, off the Revit thread: a slow old service does not hold up
            // the others. One client keeps a few requests to each server at once, whichever versions they are for.
            using var cancellation = new CancellationTokenSource();
            var client = new RevitServerClient(RevitAPI.Application.Username, cancellation.Token);
            var stopwatch = Stopwatch.StartNew();
            var reading = Task.Run(() => Task.WhenAll(servers.Select(s => client.ReadServer(s.Version, s.Server))));

            ShowProgress(servers.Count, client, reading, cancellation);

            // A part of the servers would make the pickers lose the rest: the file stays as it was.
            if (cancellation.IsCancellationRequested)
            {
                MessageDialog.Show("Создание структуры отменено, файл структуры не изменён.", Title, icon: MessageIcon.Information);
                return Result.Cancelled;
            }

            var read = servers
                .Zip(reading.GetAwaiter().GetResult(), (s, result) => (s.Version, s.Order, Result: result))
                .ToList();

            // A server without a single project or model is left out, as the pickers would show it empty.
            // The servers of each version keep the order of RSN.ini.
            var written = read.Where(r => r.Result.Node?.HasElements == true).ToList();
            var root = new XElement("RevitServer",
                written
                    .GroupBy(r => r.Version)
                    .Select(g => new XElement("RSN" + g.Key, g.OrderBy(r => r.Order).Select(r => r.Result.Node))));

            // The file the Revit Server pickers of BIMPlugins.Windows read.
            var structureFile = RSN.StructureFilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(structureFile));
            new XDocument(root).Save(structureFile);

            // How long each server took, the slowest first, to see what the time goes on; then what could not be read.
            // A server's time is from its first request to its last, waiting for its turn among the versions of the same server included.
            var report = new List<string> { $"Структура сохранена за {FormatTime(stopwatch.Elapsed)}, серверов: {written.Count}.", "", "Время чтения:" };
            report.AddRange(read
                .Where(r => r.Result.Node != null)
                .OrderByDescending(r => r.Result.Elapsed)
                .Select(r => $"Revit {r.Version}, {r.Result.Server}: {FormatTime(r.Result.Elapsed)}, " +
                    $"проектов {r.Result.Node.Elements("project").Count()}, моделей {r.Result.Node.Descendants("file").Count()}"));

            var notRead = read
                .OrderBy(r => r.Version)
                .ThenBy(r => r.Order)
                .SelectMany(r => r.Result.Errors.OrderBy(e => e).Select(error => $"Revit {r.Version}, {r.Result.Server}{error}"))
                .ToList();

            if (notRead.Count != 0)
                report.AddRange(notRead.Prepend("Не прочитаны:").Prepend(""));

            ReportDialog.Show(report, Title);

            return Result.Succeeded;
        }

        private static string FormatTime(TimeSpan time) => $"{(int)time.TotalMinutes} мин {time.Seconds:00} с";

        // The progress on the Revit thread, until the servers are read. While the servers give their lists of projects,
        // the total is not known and the bar runs without percent; after that it only goes forward,
        // by the projects read of all the projects of all the versions.
        private static void ShowProgress(int serverCount, RevitServerClient client, Task reading, CancellationTokenSource cancellation)
        {
            using var progressBar = new RevitProgressBar(hasCancelButton: true) { InitializeMilliseconds = 0 };

            while (!reading.Wait(50))
            {
                var isListed = client.ServersListed == serverCount;
                var operation = isListed
                    ? $"Revit Server: проектов {client.ProjectsRead} из {client.ProjectsFound}, моделей {client.ModelsFound}"
                    : $"Revit Server: список проектов, серверов {client.ServersListed} из {serverCount}";

                progressBar
                    .SetCurrentOperation(operation)
                    .SetIsIndeterminate(!isListed)
                    .SetMaximumValue(Math.Max(client.ProjectsFound, 1))
                    .SetCurrentValue(isListed ? client.ProjectsRead : 0)
                    .Increment(0);

                if (progressBar.IsCancelling())
                    cancellation.Cancel();
            }
        }

        // The servers of each version: those written in code, otherwise those of RSN.ini of that version.
        private static Dictionary<string, string[]> GetServers()
        {
            var servers = new Dictionary<string, string[]>();

            if (Directory.Exists(RevitServerFolder))
            {
                foreach (var folder in Directory.GetDirectories(RevitServerFolder, "Revit Server *"))
                {
                    var match = RevitServerVersion.Match(Path.GetFileName(folder));
                    var rsnIni = Path.Combine(folder, "Config", "RSN.ini");
                    if (!match.Success || !File.Exists(rsnIni))
                        continue;

                    var names = File.ReadAllLines(rsnIni)
                        .Select(l => l.Trim())
                        .Where(l => l.Length != 0)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToArray();

                    if (names.Length != 0)
                        servers[match.Groups[1].Value] = names;
                }
            }

            foreach (var codeServers in CodeServers)
                servers[codeServers.Key] = codeServers.Value;

            return servers;
        }
    }

    /// <summary>
    /// Reads the folders and models of a Revit Server through its REST API, as the "Open" dialog of Revit does.
    /// </summary>
    internal sealed class RevitServerClient(string username, CancellationToken cancellation)
    {
        private int _serversListed;
        private int _projectsFound;
        private int _projectsRead;
        private int _modelsFound;

        /// <summary>The servers that gave their list of projects, or failed to; once all have, <see cref="ProjectsFound"/> is final.</summary>
        public int ServersListed => Volatile.Read(ref _serversListed);

        /// <summary>The projects of the servers listed so far.</summary>
        public int ProjectsFound => Volatile.Read(ref _projectsFound);

        /// <summary>The projects read to the end, with all their folders, whether or not every folder could be read.</summary>
        public int ProjectsRead => Volatile.Read(ref _projectsRead);

        /// <summary>The models found so far.</summary>
        public int ModelsFound => Volatile.Read(ref _modelsFound);

        // A request may take long: the services of Revit Server 2019 and 2020 give the list of projects in one to two minutes.
        // The time counts from sending: a request waiting for its turn to a server is not timed. The cancel button stops it sooner.
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(5) };

        // Requests to one service of a server (one version of Revit Server) at once: enough to read a large server quickly,
        // few enough not to load it. The versions on one computer are read each with its own requests.
        private const int RequestsPerServer = 6;

        // A request the network failed is sent once more before the folder is given up; one the server did not answer in time is not,
        // as it would only make the wait twice as long.
        private const int Attempts = 2;

        // Deeper folders are not read: a server that answered a path with another folder would otherwise be read endlessly.
        private const int MaxDepth = 20;

        // Keyed by "version|server".
        private readonly ConcurrentDictionary<string, SemaphoreSlim> _serverTurns = new(StringComparer.OrdinalIgnoreCase);

        // The versions read on each computer.
        private readonly ConcurrentDictionary<string, int> _serverVersions = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// The server as an element of the structure, null if it could not be read at all;
        /// and the folders that could not be read, as ", |Project|Folder: why", or ": why" for the whole server.
        /// </summary>
        public sealed class ServerResult(string server, XElement node, List<string> errors, TimeSpan elapsed)
        {
            /// <summary>From the first request to the server to the last.</summary>
            public TimeSpan Elapsed { get; } = elapsed;

            public string Server { get; } = server;
            public XElement Node { get; } = node;
            public List<string> Errors { get; } = errors;
        }

        public async Task<ServerResult> ReadServer(string version, string server)
        {
            // .NET Framework keeps two connections to a computer unless told otherwise; each version on it has its own requests.
            var versions = _serverVersions.AddOrUpdate(server, 1, (_, count) => count + 1);
            ServicePointManager.FindServicePoint(new Uri($"http://{server}/")).ConnectionLimit = RequestsPerServer * versions;

            var stopwatch = Stopwatch.StartNew();
            var errors = new List<string>();
            var node = new XElement("server", new XAttribute("name", XmlSafe(server)));

            // The server is in the structure if at least its list of projects was read.
            var isRead = await AddContents(version, server, [], node, errors).ConfigureAwait(false);
            return new ServerResult(server, isRead ? node : null, errors, stopwatch.Elapsed);
        }

        // The folders of the top level are projects. Revit Server keeps each model as "Name.rvt"; names starting with "_" are left out.
        // A folder that cannot be read is told and left empty, and the others are read on. False if this folder could not be read.
        private async Task<bool> AddContents(string version, string server, List<string> path, XElement parent, List<string> errors)
        {
            JObject contents;
            try
            {
                if (path.Count > MaxDepth)
                    throw new InvalidOperationException("слишком глубокая вложенность папок");

                contents = await GetContents(version, server, path).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                // A cancelled reading is not an error of the folder.
                if (!cancellation.IsCancellationRequested)
                {
                    var why = ex is TaskCanceledException ? "сервер не ответил" : ex.GetBaseException().Message;
                    lock (errors)
                        errors.Add(path.Count == 0 ? $": {why}" : $", |{string.Join("|", path)}: {why}");
                }

                if (path.Count == 0)
                    Interlocked.Increment(ref _serversListed);

                return false;
            }

            // An empty folder is not asked for its contents: the server tells it has none.
            var folders = (contents["Folders"] as JArray ?? [])
                .Select(f => (Name: (string)f["Name"], IsModel: false, HasContents: (bool?)f["HasContents"] ?? true));
            var models = (contents["Models"] as JArray ?? [])
                .Select(m => (Name: (string)m["Name"], IsModel: true, HasContents: false));

            // The elements are added in order first; the folders are filled at the same time after.
            var subfolders = new List<(XElement Folder, string Name)>();
            foreach (var (name, isModel, hasContents) in folders.Concat(models)
                .Where(i => !string.IsNullOrEmpty(i.Name) && !i.Name.StartsWith("_"))
                .OrderBy(i => i.Name))
            {
                if (isModel)
                {
                    parent.Add(new XElement("file", new XAttribute("name", XmlSafe(name))));
                    Interlocked.Increment(ref _modelsFound);
                    continue;
                }

                var folder = new XElement(path.Count == 0 ? "project" : "folder", new XAttribute("name", XmlSafe(name)));
                parent.Add(folder);

                if (hasContents)
                    subfolders.Add((folder, name));
            }

            // The list of projects is known: they are counted before the server counts as listed, so that the total is whole by then.
            // An empty project is read already.
            var isServer = path.Count == 0;
            if (isServer)
            {
                var projectCount = parent.Elements("project").Count();
                Interlocked.Add(ref _projectsFound, projectCount);
                Interlocked.Add(ref _projectsRead, projectCount - subfolders.Count);
                Interlocked.Increment(ref _serversListed);
            }

            await Task.WhenAll(subfolders.Select(async s =>
            {
                await AddContents(version, server, [.. path, s.Name], s.Folder, errors).ConfigureAwait(false);
                if (isServer)
                    Interlocked.Increment(ref _projectsRead);
            })).ConfigureAwait(false);

            return true;
        }

        // GET http://server/RevitServerAdminRESTService2024/AdminRESTService.svc/|Folder|Subfolder/contents
        private async Task<JObject> GetContents(string version, string server, List<string> path)
        {
            var restPath = "|" + string.Join("|", path.Select(Uri.EscapeDataString));
            var url = $"http://{server}/RevitServerAdminRESTService{version}/AdminRESTService.svc/{restPath}/contents";

            var turn = _serverTurns.GetOrAdd($"{version}|{server}", _ => new SemaphoreSlim(RequestsPerServer));
            await turn.WaitAsync(cancellation).ConfigureAwait(false);
            try
            {
                for (var attempt = 1; ; attempt++)
                {
                    try
                    {
                        using var request = new HttpRequestMessage(HttpMethod.Get, url);
                        request.Headers.Add("User-Name", username);
                        request.Headers.Add("User-Machine-Name", Environment.MachineName);
                        request.Headers.Add("Operation-GUID", Guid.NewGuid().ToString());

                        using var response = await Http.SendAsync(request, cancellation).ConfigureAwait(false);
                        response.EnsureSuccessStatusCode();

                        return JObject.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                    }
                    catch (HttpRequestException) when (attempt < Attempts && !cancellation.IsCancellationRequested)
                    {
                    }
                }
            }
            finally
            {
                turn.Release();
            }
        }

        // A name without the characters XML cannot hold, so that saving the structure cannot fail on one odd name.
        private static string XmlSafe(string name) => new(name.Where(XmlConvert.IsXmlChar).ToArray());
    }
}
