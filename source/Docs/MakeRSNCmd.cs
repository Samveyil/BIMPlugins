using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BIMPlugins.ExtStorage;
using BIMPlugins.Windows;
using BIMPlugins.Windows.RevitServer;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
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
            var serversByVersion = GetServers();
            if (serversByVersion.Count == 0)
            {
                MessageDialog.Show($"Не найдено ни одного RSN.ini в {RevitServerFolder}\\Revit Server <версия>\\Config.", Title, icon: MessageIcon.Warning);
                return Result.Cancelled;
            }

            // Different servers are read at the same time, the versions of one server one after another: .NET Framework keeps
            // two connections to a server, and requests waiting for them would run out of time in the queue.
            // The work runs off the Revit thread, so that waiting for it cannot lock up.
            var client = new RevitServerClient(RevitAPI.Application.Username);
            var serverTasks = serversByVersion
                .SelectMany(v => v.Value.Select((server, order) => (Version: v.Key, Server: server, Order: order)))
                .GroupBy(s => s.Server, StringComparer.OrdinalIgnoreCase)
                .Select(async sameServer =>
                {
                    var serverResults = new List<(string Version, int Order, RevitServerClient.ServerResult Result)>();
                    foreach (var (version, server, order) in sameServer)
                        serverResults.Add((version, order, await client.ReadServer(version, server).ConfigureAwait(false)));

                    return serverResults;
                });

            var results = Task.Run(() => Task.WhenAll(serverTasks))
                .GetAwaiter()
                .GetResult()
                .SelectMany(r => r)
                .ToList();

            // The servers of each version keep the order of RSN.ini.
            var root = new XElement("RevitServer",
                results
                    .Where(r => r.Result.Node != null)
                    .GroupBy(r => r.Version)
                    .OrderBy(g => g.Key)
                    .Select(g => new XElement("RSN" + g.Key, g.OrderBy(r => r.Order).Select(r => r.Result.Node))));

            // The file the Revit Server pickers of BIMPlugins.Windows read.
            var structureFile = RSN.StructureFilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(structureFile));
            new XDocument(root).Save(structureFile);

            var serverCount = results.Count(r => r.Result.Node != null);
            var unavailable = results
                .OrderBy(r => r.Version)
                .ThenBy(r => r.Order)
                .SelectMany(r => r.Result.Errors.Select(error => $"Revit {r.Version}, {r.Result.Server}{error}"))
                .ToList();

            if (unavailable.Count != 0)
                ReportDialog.Show(unavailable.Prepend($"Структура сохранена, серверов: {serverCount}. Не прочитаны:"), Title);
            else
                MessageDialog.Show($"Структура сохранена, серверов: {serverCount}.", Title, icon: MessageIcon.Information);

            return Result.Succeeded;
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
    internal sealed class RevitServerClient(string username)
    {
        // One request may take a while on a large folder; a server that does not answer at all fails after it.
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };

        // A request that failed is sent once more before the folder is given up.
        private const int Attempts = 2;

        /// <summary>
        /// The server as an element of the structure, null if it could not be read at all;
        /// and the folders that could not be read, as ", |Project|Folder: why", or ": why" for the whole server.
        /// </summary>
        public sealed class ServerResult(string server, XElement node, List<string> errors)
        {
            public string Server { get; } = server;
            public XElement Node { get; } = node;
            public List<string> Errors { get; } = errors;
        }

        public async Task<ServerResult> ReadServer(string version, string server)
        {
            var errors = new List<string>();
            var node = new XElement("server", new XAttribute("name", server));

            // The server is in the structure if at least its list of projects was read.
            var isRead = await AddContents(version, server, [], node, errors).ConfigureAwait(false);
            return new ServerResult(server, isRead ? node : null, errors);
        }

        // The folders of the top level are projects. Revit Server keeps each model as "Name.rvt"; names starting with "_" are left out.
        // A folder that cannot be read is told and left empty; the others are read on. False if this folder could not be read.
        private async Task<bool> AddContents(string version, string server, List<string> path, XElement parent, List<string> errors)
        {
            JObject contents;
            try
            {
                contents = await GetContents(version, server, path).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
            {
                var why = ex is TaskCanceledException ? "сервер не ответил" : ex.GetBaseException().Message;
                errors.Add(path.Count == 0 ? $": {why}" : $", |{string.Join("|", path)}: {why}");
                return false;
            }

            // An empty folder is not asked for its contents: the server tells it has none.
            var folders = (contents["Folders"] as JArray ?? [])
                .Select(f => (Name: (string)f["Name"], IsModel: false, HasContents: (bool?)f["HasContents"] ?? true));
            var models = (contents["Models"] as JArray ?? [])
                .Select(m => (Name: (string)m["Name"], IsModel: true, HasContents: false));

            foreach (var (name, isModel, hasContents) in folders.Concat(models).Where(i => !i.Name.StartsWith("_")).OrderBy(i => i.Name))
            {
                if (isModel)
                {
                    parent.Add(new XElement("file", new XAttribute("name", name)));
                    continue;
                }

                var folder = new XElement(path.Count == 0 ? "project" : "folder", new XAttribute("name", name));
                if (hasContents)
                    await AddContents(version, server, [.. path, name], folder, errors).ConfigureAwait(false);

                parent.Add(folder);
            }

            return true;
        }

        // GET http://server/RevitServerAdminRESTService2024/AdminRESTService.svc/|Folder|Subfolder/contents
        private async Task<JObject> GetContents(string version, string server, List<string> path)
        {
            var restPath = "|" + string.Join("|", path.Select(Uri.EscapeDataString));
            var url = $"http://{server}/RevitServerAdminRESTService{version}/AdminRESTService.svc/{restPath}/contents";

            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    using var request = new HttpRequestMessage(HttpMethod.Get, url);
                    request.Headers.Add("User-Name", username);
                    request.Headers.Add("User-Machine-Name", Environment.MachineName);
                    request.Headers.Add("Operation-GUID", Guid.NewGuid().ToString());

                    using var response = await Http.SendAsync(request).ConfigureAwait(false);
                    response.EnsureSuccessStatusCode();

                    return JObject.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                }
                catch (Exception ex) when (attempt < Attempts && ex is HttpRequestException or TaskCanceledException)
                {
                }
            }
        }
    }
}
