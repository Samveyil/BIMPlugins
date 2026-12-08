using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using BIMPlugins.Docs.Classes;
using BIMPlugins.ExtStorage;
using BIMPlugins.ExtStorage.Extensions;
using BIMPlugins.Localization;
using BIMPlugins.Windows;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace BIMPlugins
{
    /// <summary>
    /// Runs what another Revit asked for when it started this one: "/openDocs" opens projects,
    /// "/relinquish" relinquishes elements under another user name and closes Revit.
    /// </summary>
    public class AutoRun_Application : IExternalApplication
    {
        private UIControlledApplication _uiControlApp;
        private readonly UIApplication _uiApp = RevitAPI.UIApplication;
        private string _versionNumber;

        public Result OnShutdown(UIControlledApplication application)
        {
            return Result.Succeeded;
        }

        public Result OnStartup(UIControlledApplication application)
        {
            _uiControlApp = application;
            StringsCulture.Apply(application);
            _versionNumber = _uiApp.Application.VersionNumber;

            switch (Environment.GetCommandLineArgs().FirstOrDefault(arg => arg.StartsWith("/")))
            {
                case "/openDocs":
                    _uiControlApp.Idling += OpenDocs;
                    break;

                case "/relinquish":
                    _uiControlApp.Idling += Relinquish;
                    break;
            }

            return Result.Succeeded;
        }

        // The files of this version in the file the other Revit wrote; null if there are none.
        private XElement ReadVersion(string settingsFile) => File.Exists(settingsFile)
            ? XDocument.Load(settingsFile).Descendants("version").FirstOrDefault(v => v.Attribute("name")?.Value == _versionNumber)
            : null;

        private void OpenDocs(object sender, IdlingEventArgs e)
        {
            _uiControlApp.Idling -= OpenDocs;
            _uiApp.DialogBoxShowing += RevitSessions.HidePartitionsDialog;

            try
            {
                var settingsFile = RevitSessions.OpenDocsFile;
                var xVersion = ReadVersion(settingsFile);
                if (xVersion == null)
                {
                    MessageDialog.Show(string.Format(Strings.Docs_NoProjectsToOpen, _versionNumber), Strings.Docs_FindProject, icon: MessageIcon.Warning);
                    return;
                }

                var isDetached = xVersion.Document.Descendants("settings").FirstOrDefault()?.Attribute("isDetached")?.Value == "true";

                // A file that cannot be opened does not stop the others; why it failed is shown at the end.
                var errors = new List<string>();
                foreach (var xFile in xVersion.Elements("filePath"))
                {
                    var mPath = ModelPathUtils.ConvertUserVisiblePathToModelPath(xFile.Attribute("path").Value);

                    string error;
                    var uiDoc = isDetached
                        ? mPath.OpenAndActivateDetachedDocument(out error)
                        : mPath.OpenAndActivateLocalDocument(out error);

                    if (uiDoc == null)
                        errors.Add(error);
                }

                if (errors.Count != 0)
                    ReportDialog.Show(errors, Strings.Docs_OpenFailed);
            }
            catch (Exception ex)
            {
                MessageDialog.Show(ex.Message, Strings.Docs_FindProject, icon: MessageIcon.Error);
            }
            finally
            {
                _uiApp.DialogBoxShowing -= RevitSessions.HidePartitionsDialog;
            }
        }

        private void Relinquish(object sender, IdlingEventArgs e)
        {
            _uiControlApp.Idling -= Relinquish;

            XElement xVersion;
            try
            {
                xVersion = ReadVersion(RevitSessions.RelinquishFile);
            }
            catch (Exception ex)
            {
                MessageDialog.Show(ex.Message, Strings.Relinquish_Relinquishing, icon: MessageIcon.Error);
                return;
            }

            if (xVersion == null)
            {
                MessageDialog.Show(string.Format(Strings.Docs_NoProjectsToRelinquish, _versionNumber), Strings.Relinquish_Relinquishing, icon: MessageIcon.Warning);
                return;
            }

            var username = RevitAPI.Application.Username;
            var toShow = new List<string>();
            try
            {
                // A project that fails does not stop the others.
                foreach (var xFile in xVersion.Elements("filePath"))
                {
                    var filePath = xFile.Attribute("path").Value;
                    try
                    {
                        toShow.Add(RelinquishProject(filePath, username));
                    }
                    catch (Exception ex)
                    {
                        toShow.Add($"{Path.GetFileName(filePath)}: {ex.Message}");
                    }
                }
            }
            finally
            {
                // The name this Revit had before goes back whatever happened, so that it does not keep working under another name.
                var previousUsername = xVersion.Attribute("previousUsername")?.Value ?? Environment.UserName;
                if (!RevitSessions.WriteUsername(_versionNumber, previousUsername, out var error))
                    toShow.Add(error);
            }

            ReportDialog.Show(toShow, Strings.Relinquish_Relinquishing);

            // This Revit was started only to relinquish: it closes without asking about the projects.
            Process.GetCurrentProcess().Kill();
        }

        private static string RelinquishProject(string filePath, string username)
        {
            var fileName = Path.GetFileName(filePath);

            var doc = ModelPathUtils.ConvertUserVisiblePathToModelPath(filePath).OpenLocalDocument(out var error);
            if (doc == null)
                return error;

            string result;
            var relinquished = WorksharingUtils.RelinquishOwnership(doc, new RelinquishOptions(true), null);
            if (relinquished.GetRelinquishedWorksets().Count != 0 || relinquished.GetRelinquishedElements().Count != 0)
            {
                result = string.Format(Strings.Relinquish_Done, fileName, username);
            }
            else
            {
                doc.SynchronizeWithCentral(Strings.Relinquish_SyncComment);
                result = string.Format(Strings.Relinquish_DoneBySync, fileName, username);
            }

            doc.Close(false);
            return result;
        }
    }
}
