using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BIMPlugins.ExtStorage.Extensions;
using BIMPlugins.Families.WPF;
using BIMPlugins.Localization;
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
                MessageDialog.Show(Strings.BindParameters_OpenHost, Strings.BindParameters_Title, icon: MessageIcon.Warning);
                return Result.Cancelled;
            }

            var instance = uiDoc.ToSelectedElements().OfType<FamilyInstance>().FirstOrDefault()
                ?? uiDoc.PickElement<FamilyInstance>(Strings.BindParameters_PickNested);
            if (instance == null)
                return Result.Cancelled;

            var window = new BindParametersWindow(new BindParametersVM(instance));
            window.ShowDialog();

            return Result.Succeeded;
        }
    }
}
