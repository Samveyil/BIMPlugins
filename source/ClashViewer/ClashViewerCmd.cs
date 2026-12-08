using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BIMPlugins.ClashViewer.WPF;

namespace BIMPlugins.ClashViewer
{
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public class ClashViewerCmd : IExternalCommand
    {
        // One window for the whole Revit session: closing only hides it, so the open report stays.
        private static ClashViewerWindow _window;

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            _window ??= new ClashViewerWindow();

            _window.Show();
            _window.Activate();

            return Result.Succeeded;
        }
    }
}
