namespace BIMPlugins.Views.WPF
{
    public partial class SectionBoxView
    {
        public SectionBoxView()
        {
            InitializeComponent();
            DataContext = new SectionBoxVM();
        }
    }
}
