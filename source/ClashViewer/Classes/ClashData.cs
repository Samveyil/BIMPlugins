using BIMPlugins.Localization;
using System;
using System.Globalization;
using System.Windows.Data;

namespace BIMPlugins.ClashViewer.Classes
{
    /// <summary>
    /// The words written to the shared sync files and read from Navisworks reports. They stay in Russian whatever the language
    /// of Revit, so that the files of earlier versions and of other users keep working; the window shows them translated.
    /// </summary>
    public static class ClashData
    {
        public const string StatusActive = "Активная";
        public const string StatusFixed = "Исправленная";
        public const string StatusNotClash = "Не коллизия";

        // The status "in work" of the old sync files, read as active.
        public const string StatusInWork = "В работе";

        // History comments: "<HistoryStatus> <old> => <new>" and "<HistoryRole> <Department> <role>".
        public const string HistoryStatus = "Статус:";
        public const string HistoryRole = "Выбран новый ответственный:";
        public const string HistoryRoleShort = "Выбран новый отв";
        public const string Department = "Отдел";

        // The folders and files next to the report.
        public const string CommentsFolder = "Комментарии";
        public const string ArchiveFolder = "Архив";
        public const string OldSyncFilePattern = "*_Синхронизация.xml";

        // The smart tag of a Russian Navisworks report that holds the element Id.
        public const string NavisworksObjectId = "Объект Id";

        /// <summary>The text of a status in the language of the window.</summary>
        public static string GetStatusText(string status) => status switch
        {
            StatusActive => Strings.Clash_StatusActive,
            StatusFixed => Strings.Clash_StatusFixed,
            StatusNotClash => Strings.Clash_StatusNotClash,
            _ => status,
        };
    }

    /// <summary>Shows a stored status in the language of the window.</summary>
    public class StatusToTextConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            value is string status ? ClashData.GetStatusText(status) : value;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
    }
}
