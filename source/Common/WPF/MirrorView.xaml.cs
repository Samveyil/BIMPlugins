namespace BIMPlugins.Common.WPF
{
    public partial class MirrorView
    {
        public MirrorView()
        {
            InitializeComponent();
            DataContext = new MirrorVM();
        }
    }
}
