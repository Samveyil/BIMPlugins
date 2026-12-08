using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BIMPlugins.Docs.Classes;
using BIMPlugins.ExtStorage;
using BIMPlugins.ExtStorage.Extensions;
using BIMPlugins.Localization;
using BIMPlugins.Windows;
using BIMPlugins.Windows.RevitServer;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace BIMPlugins.Docs
{
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public class RSNInfoCmd : IExternalCommand
    {
        private static string Title => Strings.Docs_FindProject;

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            var files = RSN.SelectFiles();
            if (files == null || files.Count == 0)
                return Result.Cancelled;

            var isDetached = MessageDialog.Show(Strings.Docs_Detach, Title, MessageButtons.YesNo, MessageIcon.Question) == MessageResult.Yes;

            var groupedFiles = files
                .GroupBy(f => f.Version)
                .OrderBy(g => g.Key)
                .ToList();

            var uiApp = RevitAPI.UIApplication;

            // The projects of this version may open here instead of in another Revit.
            var sameVersionGroup = groupedFiles.FirstOrDefault(g => g.Key == uiApp.Application.VersionNumber);
            if (sameVersionGroup != null
                && MessageDialog.Show(Strings.Docs_OpenInThisSession, Title, MessageButtons.YesNo, MessageIcon.Question) == MessageResult.Yes)
                groupedFiles.Remove(sameVersionGroup);
            else
                sameVersionGroup = null;

            // A file that cannot be opened and a Revit that cannot be started do not stop the others; they are told at the end.
            var errors = new List<string>();

            if (groupedFiles.Count != 0)
            {
                new XDocument(
                    new XElement("revitFiles",
                        groupedFiles.Select(versionGroup => new XElement("version",
                            new XAttribute("name", versionGroup.Key),
                            versionGroup.Select(file => new XElement("filePath", new XAttribute("path", file.Path))))),
                        new XElement("settings", new XAttribute("isDetached", isDetached))))
                    .Save(RevitSessions.OpenDocsFile);

                foreach (var versionGroup in groupedFiles)
                {
                    if (!RevitSessions.TryStart(versionGroup.Key, "/openDocs", out var error))
                        errors.Add(error);
                }
            }

            if (sameVersionGroup != null)
            {
                uiApp.DialogBoxShowing += RevitSessions.HidePartitionsDialog;
                try
                {
                    foreach (var file in sameVersionGroup)
                    {
                        var mPath = ModelPathUtils.ConvertUserVisiblePathToModelPath(file.Path);

                        string error;
                        var uiDoc = isDetached
                            ? mPath.OpenAndActivateDetachedDocument(out error)
                            : mPath.OpenAndActivateLocalDocument(out error);

                        if (uiDoc == null)
                            errors.Add(error);
                    }
                }
                finally
                {
                    uiApp.DialogBoxShowing -= RevitSessions.HidePartitionsDialog;
                }
            }

            if (errors.Count != 0)
                ReportDialog.Show(errors, Strings.Docs_OpenFailed);

            return Result.Succeeded;
        }
    }
}
