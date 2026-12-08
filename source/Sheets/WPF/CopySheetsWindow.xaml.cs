using System.Windows;

namespace BIMPlugins.Sheets.WPF
{
    public partial class CopySheetsWindow : Window
    {
        public CopySheetsWindow(CopySheetsVM vm)
        {
            InitializeComponent();

            vm.CloseRequest += (s, e) => Close();
            DataContext = vm;
        }
    }
}
