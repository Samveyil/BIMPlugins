using System;
using System.Windows;

namespace BIMPlugins.ClashViewer.WPF
{
    public partial class UserFilterWindow : Window
    {
        public UserFilterWindow(UserFilterVM vm)
        {
            InitializeComponent();
            DataContext = vm;

            // The view model outlives the window: it is shown again with the same choice.
            EventHandler close = (s, e) => Close();
            vm.CloseRequest += close;
            Closed += (s, e) => vm.CloseRequest -= close;
        }
    }
}
