using BIMPlugins.Docs.Classes;
using BIMPlugins.ExtStorage;
using BIMPlugins.Localization;
using BIMPlugins.Windows;
using BIMPlugins.Windows.RevitServer;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Xml.Linq;

namespace BIMPlugins.Docs.WPF
{
    public partial class RelinquishVM : ObservableObject
    {
        private static string Title => Strings.Relinquish_Title;

        [ObservableProperty][NotifyCanExecuteChangedFor(nameof(RunCommand))] private string _username = RevitAPI.Application.Username;

        public ObservableCollection<RelinquishFile> Files { get; } = [];

        public RelinquishVM()
        {
            Files.CollectionChanged += (s, e) => RunCommand.NotifyCanExecuteChanged();
        }

        [RelayCommand]
        private void ChooseFromExplorer()
        {
            var openFileDialog = new OpenFileDialog
            {
                Multiselect = true,
                DefaultExt = ".rvt",
                Filter = Strings.Relinquish_RevitProjects,
                Title = Strings.Relinquish_SelectProject
            };

            if (openFileDialog.ShowDialog() != true)
                return;

            var version = RevitAPI.Application.VersionNumber;
            foreach (var file in openFileDialog.FileNames)
                AddFile(new RelinquishFile(file, version));
        }

        [RelayCommand]
        private void ChooseFromRSN()
        {
            var files = RSN.SelectFiles();
            if (files == null)
                return;

            foreach (var file in files)
                AddFile(new RelinquishFile(file.Path, file.Version));
        }

        private void AddFile(RelinquishFile file)
        {
            if (!Files.Contains(file))
                Files.Add(file);
        }

        [RelayCommand]
        private void RemoveProject(RelinquishFile fileItem) => Files.Remove(fileItem);

        [RelayCommand(CanExecute = nameof(CanRun))]
        private void Run()
        {
            RaiseCloseRequest();

            var errors = new List<string>();

            // Each version of Revit works under the chosen name until it has relinquished; the name it had before is kept
            // in the file, and the other Revit gives it back at the end.
            var previousUsernames = new Dictionary<string, string>();
            var xVersions = new List<XElement>();

            foreach (var versionGroup in Files.GroupBy(f => f.Version).OrderBy(g => g.Key))
            {
                var version = versionGroup.Key;
                var previousUsername = RevitSessions.ReadUsername(version);

                if (!RevitSessions.WriteUsername(version, Username, out var error))
                {
                    errors.Add(error);
                    continue;
                }

                previousUsernames[version] = previousUsername;
                xVersions.Add(new XElement("version",
                    new XAttribute("name", version),
                    new XAttribute("previousUsername", previousUsername ?? Environment.UserName),
                    versionGroup.Select(f => new XElement("filePath", new XAttribute("path", f.FilePath)))));
            }

            new XDocument(new XElement("revitFiles", xVersions)).Save(RevitSessions.RelinquishFile);

            foreach (var version in previousUsernames.Keys)
            {
                if (RevitSessions.TryStart(version, "/relinquish", out var error))
                    continue;

                errors.Add(error);

                // That Revit will not run, so its name goes back at once.
                RevitSessions.WriteUsername(version, previousUsernames[version] ?? Environment.UserName, out _);
            }

            if (errors.Count != 0)
                ReportDialog.Show(errors, Title);
        }

        private bool CanRun() => Files.Count != 0 && !string.IsNullOrWhiteSpace(Username);

        public event EventHandler CloseRequest;
        public void RaiseCloseRequest()
        {
            CloseRequest?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>A project to relinquish: its path, local or RSN://, and the Revit version to open it in.</summary>
    public sealed class RelinquishFile(string filePath, string version) : IEquatable<RelinquishFile>
    {
        public string FilePath { get; } = filePath;
        public string Version { get; } = version;

        public bool Equals(RelinquishFile other) =>
            other != null && string.Equals(FilePath, other.FilePath, StringComparison.OrdinalIgnoreCase);

        public override bool Equals(object obj) => Equals(obj as RelinquishFile);
        public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(FilePath);
    }
}
