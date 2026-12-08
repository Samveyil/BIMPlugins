using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using BIMPlugins.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;

namespace BIMPlugins.Common.WPF
{
    public partial class ViewSettingWindow : UserControl, IDockablePaneProvider
    {
        private readonly UIControlledApplication uiControlApp;

        public static readonly DockablePaneId PaneId = new DockablePaneId(new Guid("7C1430C2-03B8-4026-826A-DC542003CD8E"));

        public static string Title => Strings.ViewSettings_Title;

        private ViewSettingsVM VM { get; } = new();

        public ViewSettingWindow(UIControlledApplication application)
        {
            InitializeComponent();
            DataContext = VM;

            uiControlApp = application;
            uiControlApp.DockableFrameVisibilityChanged += new EventHandler<DockableFrameVisibilityChangedEventArgs>(UIApp_DockableFrameVisibilityChanged);
        }

        private void UIApp_DockableFrameVisibilityChanged(object sender, DockableFrameVisibilityChangedEventArgs e)
        {
            if (e.PaneId.Guid == PaneId.Guid)
            {
                if (e.DockableFrameShown)
                {
                    SubscribeToViewEvents();
                    VM.Refresh();
                }
                else
                {
                    UnsubscribeToViewEvents();
                }
            }
        }

        public static void Register(UIControlledApplication application)
        {
            application.RegisterDockablePane(PaneId, Title, new ViewSettingWindow(application));
        }


        public void SetupDockablePane(DockablePaneProviderData data)
        {
            data.FrameworkElement = this;
            data.VisibleByDefault = false;
            data.InitialState = new DockablePaneState
            {
                DockPosition = DockPosition.Right,
                TabBehind = DockablePanes.BuiltInDockablePanes.ProjectBrowser
            };
        }

        private void SubscribeToViewEvents()
        {
            uiControlApp.ViewActivated += new EventHandler<ViewActivatedEventArgs>(UIApplication_ViewActivated);
            uiControlApp.ControlledApplication.DocumentChanged += new EventHandler<DocumentChangedEventArgs>(Application_DocumentChanged);
            uiControlApp.ControlledApplication.FailuresProcessing += new EventHandler<FailuresProcessingEventArgs>(Application_FailuresProcessing);
        }
        private void UnsubscribeToViewEvents()
        {
            uiControlApp.ViewActivated -= new EventHandler<ViewActivatedEventArgs>(UIApplication_ViewActivated);
            uiControlApp.ControlledApplication.DocumentChanged -= new EventHandler<DocumentChangedEventArgs>(Application_DocumentChanged);
            uiControlApp.ControlledApplication.FailuresProcessing -= new EventHandler<FailuresProcessingEventArgs>(Application_FailuresProcessing);
        }

        private void UIApplication_ViewActivated(object sender, ViewActivatedEventArgs e)
        {
            if (e.Status == RevitAPIEventStatus.Succeeded)
            {
                try
                {
                    VM.Refresh();
                }
                catch { }
            }
        }
        // The transactions that change filters or the temporary view properties, in a Russian and an English Revit.
        private static readonly HashSet<string> RefreshTransactions = new(StringComparer.OrdinalIgnoreCase)
        {
            "Фильтр", "Свойства временного вида",
            "Filter", "Temporary View Properties"
        };

        // Activating a viewport on a sheet by double-clicking it, in a Russian and an English Revit.
        private static readonly HashSet<string> ActivateViewportTransactions = new(StringComparer.OrdinalIgnoreCase)
        {
            "Активация видового экрана",
            "Activate viewport"
        };

        private void Application_DocumentChanged(object sender, DocumentChangedEventArgs e)
        {
            try
            {
                var refresh = e.Operation == UndoOperation.TransactionCommitted
                    ? e.GetTransactionNames().Any(RefreshTransactions.Contains)
                    : e.Operation == UndoOperation.TransactionUndone || e.Operation == UndoOperation.TransactionRedone;

                if (refresh)
                    VM.Refresh();
            }
            catch { }
        }
        private void Application_FailuresProcessing(object sender, FailuresProcessingEventArgs e)
        {
            try
            {
                if (ActivateViewportTransactions.Contains(e.GetFailuresAccessor().GetTransactionName()))
                {
                    VM.Refresh();
                }
            }
            catch { }
        }
    }
}
