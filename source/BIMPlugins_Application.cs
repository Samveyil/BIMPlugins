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
            RibbonPanel commonPanel = application.CreateRibbonPanel(tabName, "Утилиты");

            var whoDidButton = commonPanel.CreatePushButton<WhoDidCmd, NotAvailableInFamilyEditor>("Кто сделал\nэто?").SetShowText()
                .SetLargeImage("angry-32.png")
                .SetToolTip("Позволяет узнать создателя, владельца и последнего редактора выбранного элемента");

            var projectPanelLargeStackedItems = new PushButton[]
            {
                whoDidButton,
                commonPanel.CreatePushButton<RotateElementsCmd, NotAvailableInFamilyEditor>("Повернуть").SetShowText()
                    .SetLargeImage("rotate-32.png")
                    .SetToolTip("Поворачивает элементы вокруг своей оси на заданный угол"),
                commonPanel.CreatePushButton<SuperFilterCmd, NotAvailableInFamilyEditor>("Суперфильтр").SetShowText()
                    .SetLargeImage("superFilter.tiff")
                    .SetToolTip("Фильтр элементов по параметрам"),
                commonPanel.CreatePushButton<SumCmd, NotAvailableInFamilyEditor>("Сумма").SetShowText()
                    .SetLargeImage("calculator-32.png")
                    .SetToolTip("Сумма параметров"),
            };
            commonPanel.RowLargeStackedItems(projectPanelLargeStackedItems);

            var projectPanelStackedItems = new PushButton[]
            {
                commonPanel.CreatePushButton<MirrorCmd, NotAvailableInFamilyEditor>("Зеркало").SetShowText()
                    .SetLargeImage("mirror-32.png")
                    .SetToolTip("Поиск отзеркаленных семейств"),
                commonPanel.CreatePushButton<ViewSettingsCmd, NotAvailableInFamilyEditor>("Настройка\nвидимости").SetShowText()
                    .SetLargeImage("bulb-32.png")
                    .SetToolTip("Настроить видимость фильтров и рабочих наборов"),
                commonPanel.CreatePushButton<GetFaceAreaCmd, NotAvailableInFamilyEditor>("Площадь\nграней").SetShowText()
                    .SetLargeImage("areaSum-32.png")
                    .SetToolTip("Вычисляет суммарную площадь выбранных граней")
            };
            commonPanel.RowStackedItems(projectPanelStackedItems);

            //Изменить
            var tempPanel = _uiControlApp.CreateOrSelectPanel("Temp");

            _whoDidButton = whoDidButton.ToAWRibbonItem<Autodesk.Windows.RibbonButton>().Clone() as Autodesk.Windows.RibbonButton;
            _whoDidButton.ShowText = true;
            _whoDidButton.Orientation = System.Windows.Controls.Orientation.Vertical;
            
            _fastSelectButton = tempPanel.CreatePushButton<FastSelectCmd, NotAvailableInFamilyEditor>("Быстрый\nвыбор")
                .SetLargeImage("fastSelect-32.png")
                .SetToolTip("Позволяет выбрать элементы одиннаковой категории или все экземпляры одного семейства")
                .ToAWRibbonItem<Autodesk.Windows.RibbonButton>();

            tempPanel.Remove();

            _modifyPanel = RibbonModifyUtils.CreateRibbonPanel(tabName, [_whoDidButton, _fastSelectButton]);
            _modifyPanel.IsVisible = false;

            var modifyTab = RibbonModifyUtils.RibbonTab();
            modifyTab.Panels.CollectionChanged += new NotifyCollectionChangedEventHandler(OnCollectionChanged);

            //Коллизии
            RibbonPanel nwcPanel = application.CreateRibbonPanel(tabName, "Коллизии");
            nwcPanel.CreatePushButton<ClashViewerCmd, AlwaysAvailable>("Просмотр").SetShowText(true)
                .SetLargeImage("clashManager.tiff")
                .SetToolTip("Позволяет просматривать коллизии из отчета Navisworks");

            //Виды
            RibbonPanel viewsPanel = application.CreateRibbonPanel(tabName, "Виды");
            viewsPanel.CreatePushButton<ColourFilterCmd, NotAvailableInFamilyEditor>("Цветные\nфильтры").SetShowText(true)
                .SetLargeImage("colorFilter.tiff")
                .SetToolTip("Позволяет создавать цветные фильтры на виде по значениям выбранного параметра выбранных категорий");
            viewsPanel.CreatePushButton<ImageFromLegendCmd, NotAvailableInFamilyEditor>("Изображения\nиз легенд").SetShowText(true)
                .SetLargeImage("imageFromLegend-32.png")
                .SetToolTip("Позволяет сохранить в проекте изображения из легенд");
            viewsPanel.CreatePushButton<SectionBoxCmd, NotAvailableInFamilyEditor>("Обрезка\nпо уровням").SetShowText(true)
                .SetLargeImage(@"/BIMPlugins.Windows;component/Resources/sectionBox-32.png")
                .SetToolTip("Обрезка 3D-вида по выбранным уровням");
            viewsPanel.CreatePushButton<CropBoxOn3DCmd, NotAvailableInFamilyEditor>("Секущий\nдиапазон").SetShowText(true)
                .SetLargeImage("cropBox-32.png")
                .SetToolTip("Показ секущего диапазона видов в цвете на 3D");
            viewsPanel.CreatePushButton<ActivateByIdCmd, NotAvailableInFamilyEditor>("Перейти\nпо Id").SetShowText(true)
                .SetLargeImage("getSheetById.tiff")
                .SetToolTip("Позволяет открыть вид по его Id или по Id элемента, привязанному к этому виду, из буфера обмена");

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
            RibbonPanel parametersPanel = application.CreateRibbonPanel(tabName, "Параметры");
            parametersPanel.CreatePushButton<SetParameterValueCmd, NotAvailableInFamilyEditor>("Заполнятор").SetShowText(true)
                .SetLargeImage("setParameterValue.tiff")
                .SetToolTip("Позволяет заполнить параметр у выбранных элементов по выбранной логике работы");
            parametersPanel.CreatePushButton<CopyPropertiesCmd, NotAvailableInFamilyEditor>("Копирование\nсвойств").SetShowText(true)
                .SetLargeImage("copyProperties.tiff")
                .SetToolTip("Позволяет скопировать свойства с одного элемента на другой");
            parametersPanel.CreatePushButton<NumerateCmd, NotAvailableInFamilyEditor>("Нумерация").SetShowText(true)
                .SetLargeImage("numerate.tiff")
                .SetToolTip("Позволяет добавить нумерацию в указанный параметр элементов");

            //Уровни
            RibbonPanel levelPanel = application.CreateRibbonPanel(tabName, "Уровни");
            levelPanel.CreatePushButton<MoveLevelCmd, NotAvailableInFamilyEditor>("Переместить\nуровень").SetShowText(true)
                .SetLargeImage("moveLevel.tiff")
                .SetToolTip("Позволяет переместить уровень на нужную отметку, не меняя положение элементов в модели");
            levelPanel.CreatePushButton<SetNewLevelCmd, NotAvailableInFamilyEditor>("Назначить\nуровень").SetShowText(true)
                .SetLargeImage("setNewLevel.tiff")
                .SetToolTip("Позволяет изменить привязку элемента к уровню");

            //Документы
            RibbonPanel docsPanel = application.CreateRibbonPanel(tabName, "Документы");
            docsPanel.CreatePushButton<RSNInfoCmd, AlwaysAvailable>("Найти\nпроект").SetShowText(true)
                .SetLargeImage("serverInfo.tiff")
                .SetToolTip("Позволяет найти и открыть файл с Revit Server");

            // The Revit Server windows read the structure from the servers of RSN.ini of each version; servers written here
            // are used for their version instead, for example ["2024"] = ["srv4", "extrevit3"].
            RSN.Servers = new Dictionary<string, string[]>
            {
            };

            docsPanel.CreatePushButton<RelinquishCmd, AlwaysAvailable>("Освободить\nэлементы").SetShowText(true)
                .SetLargeImage("relinquish.tiff")
                .SetToolTip("Позволяет освободить все забранные элементы в проектах");
            docsPanel.CreatePushButton<CloseDocsCmd, AlwaysAvailable>("Закрыть").SetShowText(true)
                .SetLargeImage("closeDocks.tiff")
                .SetToolTip("При ошибке плагинов фоновые документы не закрываются и хранятся в памяти");

            //Семейства
            RibbonPanel familyPanel = application.CreateRibbonPanel(tabName, "Семейства");
            familyPanel.CreatePushButton<SaveFamilyCmd, AvailableInFamilyEditor>("Сохранить").SetShowText(true)
                .SetLargeImage("saveFamily.tiff")
                .SetToolTip("Позволяет пересохранить семейство без увеличения размера файла");
            familyPanel.CreatePushButton<BindParametersCmd, AvailableInFamilyEditor>("Связать\nпараметры").SetShowText(true)
                .SetLargeImage("bindFamilies.tiff")
                .SetToolTip("Позволяет связать параметры между родительским и вложенным семействами");
            familyPanel.CreatePushButton<FamilyCheckerCmd, NotAvailableInFamilyEditor>("Проверить\nсемейство").SetShowText(true)
                .SetLargeImage("checkFamily.tiff")
                .SetToolTip("Позволяет проверить работу семейства при изменении параметров");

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