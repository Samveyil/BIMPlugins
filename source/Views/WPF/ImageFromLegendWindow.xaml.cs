using System.Windows;

namespace BIMPlugins.Views.WPF
{
    public partial class ImageFromLegendWindow : Window
    {
        public ImageFromLegendWindow(ImageFromLegendVM vm)
        {
            InitializeComponent();

            vm.CloseRequest += (s, e) => Close();
            DataContext = vm;
        }
    }
}
