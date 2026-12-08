using System.Windows;

namespace BIMPlugins.Common.WPF
{
    public partial class SuperFilterWindow : Window
    {
        public SuperFilterWindow()
        {
            InitializeComponent();

            var vm = new SuperFilterVM();
            vm.CloseRequest += (s, e) => Close();
            DataContext = vm;
        }
    }
}
