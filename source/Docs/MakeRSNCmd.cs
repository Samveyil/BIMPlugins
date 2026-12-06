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

            // The servers are read at the same time; the work runs off the Revit thread, so that waiting for it cannot lock up.
            var client = new RevitServerClient(RevitAPI.Application.Username);
            var results = Task.Run(() => Task.WhenAll(serversByVersion
                    .SelectMany(v => v.Value.Select(server => client.ReadServer(v.Key, server)))))
                .GetAwaiter()
                .GetResult();

            var root = new XElement("RevitServer",
                results
                    .Where(r => r.Node != null)
                    .GroupBy(r => r.Version)
                    .OrderBy(g => g.Key)
                    .Select(g => new XElement("RSN" + g.Key, g.Select(r => r.Node))));

            // The file the Revit Server pickers of BIMPlugins.Windows read.
            var structureFile = RSN.StructureFilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(structureFile));
            new XDocument(root).Save(structureFile);

            var serverCount = results.Count(r => r.Node != null);
            var unavailable = results
                .Where(r => r.Error != null)
                .Select(r => $"Revit {r.Version}, {r.Server}: {r.Error}")
                .ToList();

            if (unavailable.Count != 0)
                ReportDialog.Show(unavailable.Prepend($"Структура сохранена, серверов: {serverCount}. Недоступны:"), Title);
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
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

        public sealed class ServerResult(string version, string server, XElement node, string error)
        {
            public string Version { get; } = version;
            public string Server { get; } = server;
            public XElement Node { get; } = node;
            public string Error { get; } = error;
        }

        /// <summary>
        /// The server as an element of the structure, with its projects, folders and models; or why it could not be read.
        /// </summary>
        public async Task<ServerResult> ReadServer(string version, string server)
        {
            try
            {
                var node = new XElement("server", new XAttribute("name", server));
                await AddContents(version, server, [], node).ConfigureAwait(false);
                return new ServerResult(version, server, node, null);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
            {
                var error = ex is TaskCanceledException ? "сервер не ответил" : ex.GetBaseException().Message;
                return new ServerResult(version, server, null, error);
            }
        }

        // The folders of the top level are projects. Revit Server keeps each model as "Name.rvt"; names starting with "_" are left out.
        private async Task AddContents(string version, string server, List<string> path, XElement parent)
        {
            var contents = await GetContents(version, server, path).ConfigureAwait(false);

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
                    await AddContents(version, server, [.. path, name], folder).ConfigureAwait(false);

                parent.Add(folder);
            }
        }

        // GET http://server/RevitServerAdminRESTService2024/AdminRESTService.svc/|Folder|Subfolder/contents
        private async Task<JObject> GetContents(string version, string server, List<string> path)
        {
            var restPath = "|" + string.Join("|", path.Select(Uri.EscapeDataString));
            var url = $"http://{server}/RevitServerAdminRESTService{version}/AdminRESTService.svc/{restPath}/contents";

            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Add("User-Name", username);
            request.Headers.Add("User-Machine-Name", Environment.MachineName);
            request.Headers.Add("Operation-GUID", Guid.NewGuid().ToString());

            using var response = await Http.SendAsync(request).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            return JObject.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
        }
    }
}
