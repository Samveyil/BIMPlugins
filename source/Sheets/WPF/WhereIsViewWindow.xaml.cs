using System.Windows;

namespace BIMPlugins.Sheets.WPF
{
    public partial class WhereIsViewWindow : Window
    {
        public WhereIsViewWindow(WhereIsViewVM vm)
        {
            InitializeComponent();
            DataContext = vm;
        }
    }
}
