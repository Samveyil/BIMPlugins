namespace BIMPlugins.Common.WPF
{
    public partial class RotateView
    {
        public RotateView()
        {
            InitializeComponent();
            DataContext = new RotateVM();
        }
    }
}
