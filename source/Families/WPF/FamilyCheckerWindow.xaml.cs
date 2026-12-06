using System.Windows;

namespace BIMPlugins.Families.WPF
{
    public partial class FamilyCheckerWindow : Window
    {
        public FamilyCheckerWindow(FamilyCheckerVM vm)
        {
            InitializeComponent();
            DataContext = vm;
        }
    }
}
