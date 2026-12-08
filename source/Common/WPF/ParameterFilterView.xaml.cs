using System.Windows;
using System.Windows.Controls;

namespace BIMPlugins.Common.WPF
{
    /// <summary>
    /// The two trees of <see cref="ParameterFilterVM"/>: all the elements on the left, the ticked ones on the right.
    /// The window puts its own controls above the left tree (<see cref="Header"/>) and under the right one (<see cref="Footer"/>).
    /// </summary>
    public partial class ParameterFilterView : UserControl
    {
        public static readonly DependencyProperty HeaderProperty =
            DependencyProperty.Register(nameof(Header), typeof(object), typeof(ParameterFilterView));

        public static readonly DependencyProperty FooterProperty =
            DependencyProperty.Register(nameof(Footer), typeof(object), typeof(ParameterFilterView));

        public ParameterFilterView()
        {
            InitializeComponent();
        }

        public object Header
        {
            get => GetValue(HeaderProperty);
            set => SetValue(HeaderProperty, value);
        }

        public object Footer
        {
            get => GetValue(FooterProperty);
            set => SetValue(FooterProperty, value);
        }

        // A click on a name expands the item, as the arrow does. SetCurrentValue keeps the IsExpanded binding,
        // so the item still learns that it is expanded and loads its children.
        private void TreeItem_Selected(object sender, RoutedEventArgs e)
        {
            if (e.OriginalSource is TreeViewItem item)
                item.SetCurrentValue(TreeViewItem.IsExpandedProperty, true);
        }
    }
}
