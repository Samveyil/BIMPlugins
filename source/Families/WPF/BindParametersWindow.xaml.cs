using System.Windows;

namespace BIMPlugins.Families.WPF
{
    public partial class BindParametersWindow : Window
    {
        public BindParametersWindow(BindParametersVM vm)
        {
            InitializeComponent();
            DataContext = vm;
            vm.CloseRequest += (s, e) => Close();
        }
    }
}
