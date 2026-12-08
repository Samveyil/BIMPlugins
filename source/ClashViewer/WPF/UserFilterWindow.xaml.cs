using System.Windows;

namespace BIMPlugins.ClashViewer.WPF
{
    public partial class UserFilterWindow : Window
    {
        public UserFilterWindow(UserFilterVM vm)
        {
            InitializeComponent();
            DataContext = vm;
        }
    }
}
