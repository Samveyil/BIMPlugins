using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BIMPlugins.ExtStorage;
using BIMPlugins.ExtStorage.Extensions;
using BIMPlugins.Localization;
using BIMPlugins.Windows;
using System.Linq;

namespace BIMPlugins.Common
{
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public class WhoDidCmd : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            var uiDoc = RevitAPI.UIDocument;
            var doc = uiDoc.Document;

            if (!doc.IsWorkshared)
            {
                MessageDialog.Show(Strings.WhoDid_NotWorkshared, Strings.WhoDid_Title, icon: MessageIcon.Warning);
                return Result.Cancelled;
            }

            var selectedElement = uiDoc.ToSelectedElements()
                .FirstOrDefault();

            if (selectedElement == null)
            {
                MessageDialog.Show(Strings.WhoDid_SelectElement, Strings.WhoDid_Title, icon: MessageIcon.Warning);
                return Result.Cancelled;
            }

            var workInfo = WorksharingUtils.GetWorksharingTooltipInfo(doc, selectedElement.Id);

            MessageDialog.Show(
                string.Format(Strings.WhoDid_Result, workInfo.Creator, workInfo.Owner, workInfo.LastChangedBy),
                Strings.WhoDid_Title, icon: MessageIcon.Information);

            return Result.Succeeded;
        }
    }
}
