using System.Windows;

namespace BIMPlugins.Docs.WPF
{
    public partial class RelinquishWindow : Window
    {
        public RelinquishWindow()
        {
            InitializeComponent();

            var vm = new RelinquishVM();
            DataContext = vm;
            vm.CloseRequest += (s, e) => Close();
        }
    }
}
