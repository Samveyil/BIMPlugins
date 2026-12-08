using System.Windows;

namespace BIMPlugins.ClashViewer.WPF
{
    public partial class ClashViewerWindow : Window
    {
        public ClashViewerWindow(ClashViewerVM vm)
        {
            InitializeComponent();
            DataContext = vm;
            Closing += ClashViewerWindow_Closing;
        }

        private void ClashViewerWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            e.Cancel = true;
            Hide();
            
            (DataContext as ClashViewerVM).Dispose();
        }
    }
}
