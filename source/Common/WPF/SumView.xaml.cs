namespace BIMPlugins.Common.WPF
{
    public partial class SumView
    {
        public SumView()
        {
            InitializeComponent();
            DataContext = new SumVM();
        }
    }
}
