using System.ComponentModel;
using System.Windows;

namespace BIMPlugins.ClashViewer.WPF
{
    public partial class ClashViewerWindow : Window
    {
        public ClashViewerWindow()
        {
            InitializeComponent();
            DataContext = new ClashViewerVM();
        }

        // The window is shown again by the next command, with the report still open.
        protected override void OnClosing(CancelEventArgs e)
        {
            e.Cancel = true;
            Hide();
        }
    }
}
