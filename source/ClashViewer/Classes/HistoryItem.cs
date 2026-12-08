using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Globalization;

namespace BIMPlugins.ClashViewer.Classes
{
    public partial class HistoryItem : ObservableObject
    {
        [ObservableProperty] private string _comment;
        [ObservableProperty] private string _author;
        [ObservableProperty] private string _chipIcon = string.Empty;

        // The initials of the author: "ivan.petrov" gives "IP".
        partial void OnAuthorChanged(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                ChipIcon = string.Empty;
                return;
            }

            var dotIndex = value.IndexOf('.');
            var initials = dotIndex != -1 && dotIndex + 1 < value.Length ? $"{value[0]}{value[dotIndex + 1]}" : value[0].ToString();
            ChipIcon = initials.ToUpper();
        }

        public HistoryItem(string comment)
        {
            Comment = comment;
        }
        public HistoryItem(string oldStatus, string newStatus)
        {
            Comment = $"{ClashData.HistoryStatus} {oldStatus} => {newStatus}";
            OldStatus = oldStatus;
        }

        private const string DateFormat = "dd-MM-yyyy HH:mm";

        // The date as it is written to the history file; empty for the items of the old sync files.
        public string Date { get; set; } = DateTime.Now.ToString(DateFormat, CultureInfo.InvariantCulture);

        // The date to sort by: the text of it would put "31-01" after "01-02".
        public DateTime Time => DateTime.TryParseExact(Date, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time
            : DateTime.MinValue;

        public string OldStatus { get; set; }
        public string OldRole { get; set; }
    }
}