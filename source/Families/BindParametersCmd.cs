using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BIMPlugins.ExtStorage.Extensions;
using BIMPlugins.Families.WPF;
using BIMPlugins.Windows;
using System.Linq;

namespace BIMPlugins.Families
{
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public class BindParametersCmd : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            var uiDoc = commandData.Application.ActiveUIDocument;

            if (!uiDoc.Document.IsFamilyDocument)
            {
                MessageDialog.Show("Откройте семейство, в которое вложено связываемое семейство.", "Связать параметры", icon: MessageIcon.Warning);
                return Result.Cancelled;
            }

            var instance = uiDoc.ToSelectedElements().OfType<FamilyInstance>().FirstOrDefault()
                ?? uiDoc.PickElement<FamilyInstance>("Выберите экземпляр вложенного семейства");
            if (instance == null)
                return Result.Cancelled;

            var window = new BindParametersWindow(new BindParametersVM(instance));
            window.ShowDialog();

            return Result.Succeeded;
        }
    }
}
