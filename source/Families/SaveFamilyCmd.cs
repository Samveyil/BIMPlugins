using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BIMPlugins.ExtStorage.Extensions;
using BIMPlugins.Windows;
using System;
using System.IO;

namespace BIMPlugins.Families
{
    // Revit spoils the size of a family saved over its own file, so the family is saved as a new file,
    // closed, and the new file takes the place of the old one.
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public class SaveFamilyCmd : IExternalCommand
    {
        private const string Title = "Сохранить семейство";

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            var uiApp = commandData.Application;
            var doc = uiApp.ActiveUIDocument.Document;
            var path = doc.PathName;

            if (!doc.IsFamilyDocument)
            {
                MessageDialog.Show("Откройте семейство.", Title, icon: MessageIcon.Warning);
                return Result.Cancelled;
            }

            if (path.IsNullOrEmpty())
            {
                MessageDialog.Show("Семейство ещё не сохранено: сохраните его в первый раз обычным способом.", Title, icon: MessageIcon.Warning);
                return Result.Cancelled;
            }

            // The family can be closed only while another document is active: the default project template of Revit is opened.
            var template = uiApp.Application.DefaultProjectTemplate;
            if (!File.Exists(template))
            {
                MessageDialog.Show("Не найден шаблон проекта по умолчанию (Параметры → Расположение файлов), который откроется вместо семейства.", Title, icon: MessageIcon.Warning);
                return Result.Cancelled;
            }

            var newPath = Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path) + "1.rfa");
            if (File.Exists(newPath))
                File.Delete(newPath);

            doc.SaveAs(newPath, new SaveAsOptions { PreviewViewId = doc.ActiveView.Id, MaximumBackups = 1 });

            uiApp.OpenAndActivateDocument(template);
            doc.Close(false);

            try
            {
                File.Copy(newPath, path, true);
                File.Delete(newPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageDialog.Show($"Не удалось заменить файл семейства: {ex.Message}\n\nСохранённое семейство: {newPath}", Title, icon: MessageIcon.Error);
                return Result.Failed;
            }

            return Result.Succeeded;
        }
    }
}
