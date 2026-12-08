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
    public class FamilyCheckerCmd : IExternalCommand
    {
        private static string Title => Strings.FamilyChecker_Title;

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            var uiDoc = commandData.Application.ActiveUIDocument;

            var famInstance = uiDoc.ToSelectedElements().OfType<FamilyInstance>().FirstOrDefault()
                ?? uiDoc.PickElement<FamilyInstance>(Strings.FamilyChecker_PickInstance);
            if (famInstance == null)
                return Result.Cancelled;

            if (!famInstance.Symbol.Family.IsEditable)
            {
                MessageDialog.Show(Strings.FamilyChecker_NotEditable, Title, icon: MessageIcon.Warning);
                return Result.Cancelled;
            }

            FamilyCheckerVM vm;
            try
            {
                vm = new FamilyCheckerVM(famInstance);
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException ex)
            {
                MessageDialog.Show(string.Format(Strings.FamilyChecker_ReadFailed, ex.Message), Title, icon: MessageIcon.Error);
                return Result.Failed;
            }

            new FamilyCheckerWindow(vm).Show();

            return Result.Succeeded;
        }
    }
}
