using Autodesk.Revit.UI.Events;
using BIMPlugins.Localization;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace BIMPlugins.Docs.Classes
{
    /// <summary>
    /// Another Revit started to open or relinquish projects: the files it reads, how it is started,
    /// and the user name in its Revit.ini.
    /// </summary>
    internal static class RevitSessions
    {
        private const string UsernameKey = "Username=";
        private const string OptionsSection = "[Options]";

        private static readonly string AppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        /// <summary>The projects to open, by Revit version, and whether to detach them.</summary>
        public static string OpenDocsFile => SettingsFile("openDocs.xml");

        /// <summary>The projects to relinquish, by Revit version, with the user name to give back to each version.</summary>
        public static string RelinquishFile => SettingsFile("relinquish.xml");

        private static string SettingsFile(string name)
        {
            var folder = Path.Combine(AppData, "BIMPlugins");
            Directory.CreateDirectory(folder);
            return Path.Combine(folder, name);
        }

        /// <summary>
        /// Starts Revit of the version with the argument for AutoRun_Application, "/openDocs" or "/relinquish".
        /// False, with why, if that Revit is not installed or does not start.
        /// </summary>
        public static bool TryStart(string version, string argument, out string error)
        {
            var revitPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "Autodesk", $"Revit {version}", "Revit.exe");

            if (!File.Exists(revitPath))
            {
                error = string.Format(Strings.Docs_RevitNotFound, version, revitPath);
                return false;
            }

            try
            {
                Process.Start(new ProcessStartInfo { FileName = revitPath, Arguments = argument, UseShellExecute = false });
                error = null;
                return true;
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                error = string.Format(Strings.Docs_RevitNotStarted, version, ex.Message);
                return false;
            }
        }

        private static string IniPath(string version) =>
            Path.Combine(AppData, "Autodesk", "Revit", $"Autodesk Revit {version}", "Revit.ini");

        /// <summary>
        /// The user name Revit of the version works under; null if it has none in its Revit.ini.
        /// </summary>
        public static string ReadUsername(string version)
        {
            var path = IniPath(version);
            if (!File.Exists(path))
                return null;

            return File.ReadAllLines(path, GetEncoding(path))
                .Select(l => l.TrimStart())
                .FirstOrDefault(l => l.StartsWith(UsernameKey, StringComparison.OrdinalIgnoreCase))?
                .Substring(UsernameKey.Length);
        }

        /// <summary>
        /// Writes the user name to Revit.ini of the version, into the Options section, adding it if needed.
        /// False, with why, if the file is missing or cannot be written.
        /// </summary>
        public static bool WriteUsername(string version, string username, out string error)
        {
            var path = IniPath(version);
            if (!File.Exists(path))
            {
                error = string.Format(Strings.Docs_NoSettingsFile, version, path);
                return false;
            }

            try
            {
                var encoding = GetEncoding(path);
                var lines = File.ReadAllLines(path, encoding).ToList();
                var line = UsernameKey + username;

                var usernameIndex = lines.FindIndex(l => l.TrimStart().StartsWith(UsernameKey, StringComparison.OrdinalIgnoreCase));
                var optionsIndex = lines.FindIndex(l => l.Trim().Equals(OptionsSection, StringComparison.OrdinalIgnoreCase));

                if (usernameIndex >= 0)
                    lines[usernameIndex] = line;
                else if (optionsIndex >= 0)
                    lines.Insert(optionsIndex + 1, line);
                else
                    lines.AddRange([OptionsSection, line]);

                File.WriteAllLines(path, lines, encoding);
                error = null;
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                error = string.Format(Strings.Docs_UsernameFailed, version, ex.Message);
                return false;
            }
        }

        private static Encoding GetEncoding(string path)
        {
            using var reader = new StreamReader(path, true);
            reader.Peek();
            return reader.CurrentEncoding;
        }

        /// <summary>
        /// Answers Yes to the dialog about worksets a central model shows on opening, so that opening goes on by itself.
        /// </summary>
        public static void HidePartitionsDialog(object sender, DialogBoxShowingEventArgs e)
        {
            if (e.DialogId.Contains("Dialog_Revit_Partitions"))
                e.OverrideResult((int)System.Windows.Forms.DialogResult.Yes);
        }
    }
}
