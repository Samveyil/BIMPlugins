namespace BIMPlugins.Common.WPF
{
    public partial class FastSelectView
    {
        public FastSelectView(FastSelectVM vm)
        {
            InitializeComponent();
            DataContext = vm;
        }
    }
}
