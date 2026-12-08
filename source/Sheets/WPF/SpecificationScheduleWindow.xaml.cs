using System.Windows;

namespace BIMPlugins.Sheets.WPF
{
    public partial class SpecificationScheduleWindow : Window
    {
        public SpecificationScheduleWindow(SpecificationScheduleVM vm)
        {
            InitializeComponent();

            vm.CloseRequest += (s, e) => Close();
            DataContext = vm;
        }
    }
}
