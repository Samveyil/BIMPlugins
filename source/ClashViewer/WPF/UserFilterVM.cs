using Autodesk.Revit.DB;
using BIMPlugins.Common.WPF;
using BIMPlugins.ExtStorage.Extensions;
using BIMPlugins.Localization;
using CommunityToolkit.Mvvm.Input;
using System.Collections.Generic;
using System.Linq;

namespace BIMPlugins.ClashViewer.WPF
{
    /// <summary>
    /// The filter of the clashes by the parameters of their elements: the same filter as the Super Filter, over the elements
    /// of the clashes of a test. The view model is kept while the test is open, so the window shows the same ticks again.
    /// </summary>
    public partial class UserFilterVM : ParameterFilterVM
    {
        public UserFilterVM(IEnumerable<Element> elements)
        {
            LoadCategories(elements);
        }

        public bool IsCommandExecuted { get; private set; }

        // The Ids of the elements found, as the numbers the clashes keep.
        public HashSet<long> FilteredIds { get; private set; } = [];

        // The conditions as text, one line a category, to show what the clashes are filtered by.
        public string SelectedFilterRules { get; private set; }

        [RelayCommand]
        private void Run()
        {
            RaiseCloseRequest();
            IsCommandExecuted = true;

            FilteredIds = GetFilteredElementIds().Select(id => (long)id.GetValue()).ToHashSet();

            var lines = GetConditions().Select(c =>
            {
                if (c.ValueParameters.Count == 0)
                    return $"{c.Category.Name}: {Strings.All}";

                var parameters = string.Join("; ", c.ValueParameters.Select(p =>
                    $"{p.Name} = {string.Join(", ", p.Values.Where(v => v.IsSelected).Select(v => v.Value))}"));

                return SelectedRule == Common.WPF.FilterRule.And && c.ValueParameters.Count > 1
                    ? $"{c.Category.Name}: {Strings.SuperFilter_And}: {parameters}"
                    : $"{c.Category.Name}: {parameters}";
            });

            SelectedFilterRules = string.Join("\n", lines);
        }
    }
}
