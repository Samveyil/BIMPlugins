using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BIMPlugins.ClashViewer;
using BIMPlugins.Common;
using BIMPlugins.Common.WPF;
using BIMPlugins.Docs;
using BIMPlugins.ExtStorage;
using BIMPlugins.ExtStorage.Extensions;
using BIMPlugins.Families;
using BIMPlugins.Levels;
using BIMPlugins.Localization;
using BIMPlugins.Parameters;
using BIMPlugins.Sheets;
using BIMPlugins.UI;
using BIMPlugins.UI.Utils;
using BIMPlugins.Views;
using BIMPlugins.Windows;
using BIMPlugins.Windows.RevitServer;
using MaterialDesignColors;
using MaterialDesignThemes.Wpf;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace BIMPlugins
{
    public class BIMPlugins_Application : IExternalApplication
    {
        public static UIControlledApplication _uiControlApp;
        public static string tabName = "BIMPlugins";

        private static Autodesk.Windows.RibbonPanel _modifyPanel;
        private static Autodesk.Windows.RibbonButton _whoDidButton;
        private static Autodesk.Windows.RibbonButton _fastSelectButton;

        public Result OnShutdown(UIControlledApplication application)
        {
            return Result.Succeeded;
        }

        public Result OnStartup(UIControlledApplication application)
        {
            _uiControlApp = application;

            // The texts follow the language of Revit: Russian in a Russian Revit, English in any other.
            Strings.IsRussian = application.ControlledApplication.Language == Autodesk.Revit.ApplicationServices.LanguageType.Russian;
            BIMPlugins.Windows.Properties.Resources.Culture = new CultureInfo(Strings.IsRussian ? "ru" : "en");

            _uiControlApp.FindOrCreateRibbonTab(tabName);
            InitializeDlls();

            try
            {
                ViewSettingWindow.Register(_uiControlApp);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message + "\n\n" + ex.StackTrace);
            }

            //Утилиты
            RibbonPanel commonPanel = application.CreateRibbonPanel(tabName, Strings.Ribbon_CommonPanel);

            var whoDidButton = commonPanel.CreatePushButton<WhoDidCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_WhoDid).SetShowText()
                .SetLargeImage("angry-32.png")
                .SetToolTip(Strings.Ribbon_WhoDidTip);

            var projectPanelLargeStackedItems = new PushButton[]
            {
                whoDidButton,
                commonPanel.CreatePushButton<RotateElementsCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_Rotate).SetShowText()
                    .SetLargeImage("rotate-32.png")
                    .SetToolTip(Strings.Ribbon_RotateTip),
                commonPanel.CreatePushButton<SuperFilterCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_SuperFilter).SetShowText()
                    .SetLargeImage("superFilter.tiff")
                    .SetToolTip(Strings.Ribbon_SuperFilterTip),
                commonPanel.CreatePushButton<SumCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_Sum).SetShowText()
                    .SetLargeImage("calculator-32.png")
                    .SetToolTip(Strings.Ribbon_SumTip),
            };
            commonPanel.RowLargeStackedItems(projectPanelLargeStackedItems);

            var projectPanelStackedItems = new PushButton[]
            {
                commonPanel.CreatePushButton<MirrorCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_Mirror).SetShowText()
                    .SetLargeImage("mirror-32.png")
                    .SetToolTip(Strings.Ribbon_MirrorTip),
                commonPanel.CreatePushButton<ViewSettingsCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_ViewSettings).SetShowText()
                    .SetLargeImage("bulb-32.png")
                    .SetToolTip(Strings.Ribbon_ViewSettingsTip),
                commonPanel.CreatePushButton<GetFaceAreaCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_FaceArea).SetShowText()
                    .SetLargeImage("areaSum-32.png")
                    .SetToolTip(Strings.Ribbon_FaceAreaTip)
            };
            commonPanel.RowStackedItems(projectPanelStackedItems);

            //Изменить
            var tempPanel = _uiControlApp.CreateOrSelectPanel("Temp");

            _whoDidButton = whoDidButton.ToAWRibbonItem<Autodesk.Windows.RibbonButton>().Clone() as Autodesk.Windows.RibbonButton;
            _whoDidButton.ShowText = true;
            _whoDidButton.Orientation = System.Windows.Controls.Orientation.Vertical;
            
            _fastSelectButton = tempPanel.CreatePushButton<FastSelectCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_FastSelect)
                .SetLargeImage("fastSelect-32.png")
                .SetToolTip(Strings.Ribbon_FastSelectTip)
                .ToAWRibbonItem<Autodesk.Windows.RibbonButton>();

            tempPanel.Remove();

            _modifyPanel = RibbonModifyUtils.CreateRibbonPanel(tabName, [_whoDidButton, _fastSelectButton]);
            _modifyPanel.IsVisible = false;

            var modifyTab = RibbonModifyUtils.RibbonTab();
            modifyTab.Panels.CollectionChanged += new NotifyCollectionChangedEventHandler(OnCollectionChanged);

            //Коллизии
            RibbonPanel nwcPanel = application.CreateRibbonPanel(tabName, Strings.Ribbon_ClashPanel);
            nwcPanel.CreatePushButton<ClashViewerCmd, AlwaysAvailable>(Strings.Ribbon_ClashViewer).SetShowText(true)
                .SetLargeImage("clashManager.tiff")
                .SetToolTip(Strings.Ribbon_ClashViewerTip);

            //Виды
            RibbonPanel viewsPanel = application.CreateRibbonPanel(tabName, Strings.Ribbon_ViewsPanel);
            viewsPanel.CreatePushButton<ColourFilterCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_ColourFilter).SetShowText(true)
                .SetLargeImage("colorFilter.tiff")
                .SetToolTip(Strings.Ribbon_ColourFilterTip);
            viewsPanel.CreatePushButton<ImageFromLegendCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_ImageFromLegend).SetShowText(true)
                .SetLargeImage("imageFromLegend-32.png")
                .SetToolTip(Strings.Ribbon_ImageFromLegendTip);
            viewsPanel.CreatePushButton<SectionBoxCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_SectionBox).SetShowText(true)
                .SetLargeImage(@"/BIMPlugins.Windows;component/Resources/sectionBox-32.png")
                .SetToolTip(Strings.Ribbon_SectionBoxTip);
            viewsPanel.CreatePushButton<CropBoxOn3DCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_CropBox).SetShowText(true)
                .SetLargeImage("cropBox-32.png")
                .SetToolTip(Strings.Ribbon_CropBoxTip);
            viewsPanel.CreatePushButton<ActivateByIdCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_ActivateById).SetShowText(true)
                .SetLargeImage("getSheetById.tiff")
                .SetToolTip(Strings.Ribbon_ActivateByIdTip);

            //Листы
            RibbonPanel sheetsPanel = application.CreateRibbonPanel(tabName, Strings.Ribbon_SheetsPanel);
            sheetsPanel.CreatePushButton<WhereIsViewCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_WhereIsView).SetShowText(true)
                .SetLargeImage("whereIsView-32.png")
                .SetToolTip(Strings.Ribbon_WhereIsViewTip);

            var sheetsPanelStackedItems = new PushButton[]
            {
                sheetsPanel.CreatePushButton<CopySheetsCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_CopySheets).SetShowText(true)
                    .SetLargeImage("copySheets-32.png")
                    .SetToolTip(Strings.Ribbon_CopySheetsTip),
                sheetsPanel.CreatePushButton<SheetsNumberingCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_SheetsNumbering).SetShowText(true)
                    .SetLargeImage("renumberSheets-32.png")
                    .SetToolTip(Strings.Ribbon_SheetsNumberingTip),
                sheetsPanel.CreatePushButton<SpecificationScheduleCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_SpecificationSchedule).SetShowText(true)
                    .SetLargeImage("specification.tiff")
                    .SetToolTip(Strings.Ribbon_SpecificationScheduleTip),
            };
            sheetsPanel.RowStackedItems(sheetsPanelStackedItems);

            //Параметры
            RibbonPanel parametersPanel = application.CreateRibbonPanel(tabName, Strings.Ribbon_ParametersPanel);
            parametersPanel.CreatePushButton<SetParameterValueCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_SetParameterValue).SetShowText(true)
                .SetLargeImage("setParameterValue.tiff")
                .SetToolTip(Strings.Ribbon_SetParameterValueTip);
            parametersPanel.CreatePushButton<CopyPropertiesCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_CopyProperties).SetShowText(true)
                .SetLargeImage("copyProperties.tiff")
                .SetToolTip(Strings.Ribbon_CopyPropertiesTip);
            parametersPanel.CreatePushButton<NumerateCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_Numerate).SetShowText(true)
                .SetLargeImage("numerate.tiff")
                .SetToolTip(Strings.Ribbon_NumerateTip);

            //Уровни
            RibbonPanel levelPanel = application.CreateRibbonPanel(tabName, Strings.Ribbon_LevelsPanel);
            levelPanel.CreatePushButton<MoveLevelCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_MoveLevel).SetShowText(true)
                .SetLargeImage("moveLevel.tiff")
                .SetToolTip(Strings.Ribbon_MoveLevelTip);
            levelPanel.CreatePushButton<SetNewLevelCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_SetNewLevel).SetShowText(true)
                .SetLargeImage("setNewLevel.tiff")
                .SetToolTip(Strings.Ribbon_SetNewLevelTip);

            //Документы
            RibbonPanel docsPanel = application.CreateRibbonPanel(tabName, Strings.Ribbon_DocsPanel);
            docsPanel.CreatePushButton<RSNInfoCmd, AlwaysAvailable>(Strings.Ribbon_RSNInfo).SetShowText(true)
                .SetLargeImage("serverInfo.tiff")
                .SetToolTip(Strings.Ribbon_RSNInfoTip);

            // The Revit Server windows read the structure from the servers of RSN.ini of each version; servers written here
            // are used for their version instead, for example ["2024"] = ["srv4", "extrevit3"].
            RSN.Servers = new Dictionary<string, string[]>
            {
            };

            docsPanel.CreatePushButton<RelinquishCmd, AlwaysAvailable>(Strings.Ribbon_Relinquish).SetShowText(true)
                .SetLargeImage("relinquish.tiff")
                .SetToolTip(Strings.Ribbon_RelinquishTip);
            docsPanel.CreatePushButton<CloseDocsCmd, AlwaysAvailable>(Strings.Ribbon_CloseDocs).SetShowText(true)
                .SetLargeImage("closeDocks.tiff")
                .SetToolTip(Strings.Ribbon_CloseDocsTip);

            //Семейства
            RibbonPanel familyPanel = application.CreateRibbonPanel(tabName, Strings.Ribbon_FamiliesPanel);
            familyPanel.CreatePushButton<SaveFamilyCmd, AvailableInFamilyEditor>(Strings.Ribbon_SaveFamily).SetShowText(true)
                .SetLargeImage("saveFamily.tiff")
                .SetToolTip(Strings.Ribbon_SaveFamilyTip);
            familyPanel.CreatePushButton<BindParametersCmd, AvailableInFamilyEditor>(Strings.Ribbon_BindParameters).SetShowText(true)
                .SetLargeImage("bindFamilies.tiff")
                .SetToolTip(Strings.Ribbon_BindParametersTip);
            familyPanel.CreatePushButton<FamilyCheckerCmd, NotAvailableInFamilyEditor>(Strings.Ribbon_FamilyChecker).SetShowText(true)
                .SetLargeImage("checkFamily.tiff")
                .SetToolTip(Strings.Ribbon_FamilyCheckerTip);

            return Result.Succeeded;
        }

        private void OnCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            var visible = RevitAPI.UIDocument?.ToSelectedElements().Count() == 1;

            _modifyPanel.IsVisible = visible;
            _fastSelectButton.IsVisible = visible;
            _whoDidButton.IsVisible = visible && RevitAPI.Document?.IsWorkshared == true;
        }

        private void InitializeDlls()
        {
            new Card();
            new Hue("Dammy", Colors.Black, Colors.White);

            _ = typeof(MessageDialog).Assembly;
        }
    }

    public class AlwaysAvailable : IExternalCommandAvailability
    {
        public bool IsCommandAvailable(UIApplication applicationData, CategorySet selectedCategories) => applicationData != null;
    }
    public class AvailableInFamilyEditor : IExternalCommandAvailability
    {
        public bool IsCommandAvailable(UIApplication applicationData, CategorySet selectedCategories)
        {
            var doc = applicationData.ActiveUIDocument?.Document;
            return doc != null && doc.IsFamilyDocument;
        }
    }
    public class NotAvailableInFamilyEditor : IExternalCommandAvailability
    {
        public bool IsCommandAvailable(UIApplication applicationData, CategorySet selectedCategories)
        {
            var doc = applicationData.ActiveUIDocument?.Document;
            return doc != null && !doc.IsFamilyDocument;
        }
    }
}