using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BIMPlugins.ExtStorage;
using BIMPlugins.Windows;
using System.Linq;

namespace BIMPlugins.Docs
{
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public class CloseDocsCmd : IExternalCommand
    {
        private const string Title = "Закрыть документы";

        // Documents a plugin opened in the background and did not close: they have no open views.
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            // Taken into a list first, as closing a document changes the documents of the application.
            var backgroundDocs = RevitAPI.Application.Documents
                .Cast<Document>()
                .Where(doc => !doc.IsLinked && new UIDocument(doc).GetOpenUIViews().Count == 0)
                .ToList();

            if (backgroundDocs.Count == 0)
            {
                MessageDialog.Show("Фоновых документов нет.", Title, icon: MessageIcon.Information);
                return Result.Succeeded;
            }

            var closed = backgroundDocs
                .Select(doc => (doc.Title, IsClosed: doc.Close(false)))
                .Select(r => r.IsClosed ? r.Title : $"{r.Title} — не удалось закрыть")
                .ToList();

            ReportDialog.Show(closed, "Закрытые документы");

            return Result.Succeeded;
        }
    }
}
