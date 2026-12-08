using Autodesk.Revit.DB;
using BIMPlugins.Classes;
using BIMPlugins.ExtStorage.Comparers;
using BIMPlugins.ExtStorage.Extensions;
using BIMPlugins.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace BIMPlugins.Common.WPF
{
    /// <summary>
    /// The filter of elements by the values of their parameters, shown by <see cref="ParameterFilterView"/>:
    /// the categories of the elements, their parameters and values to tick, and the rule that joins the ticked parameters.
    /// The Super Filter acts on the elements it finds, the clash viewer shows the clashes of them.
    /// </summary>
    public abstract partial class ParameterFilterVM : ObservableObject
    {
        [ObservableProperty] private ICollectionView _categories;
        [ObservableProperty] private ICollectionView _selectedCategories;
        [ObservableProperty] private string _filterCategory;
        [ObservableProperty] private string _filterParameter;
        [ObservableProperty] private FilterRule _selectedRule = FilterRule.Or;

        protected List<CategoryItem> CategoryItems { get; private set; } = [];

        public IReadOnlyList<Option<FilterRule>> Rules { get; } =
        [
            new(FilterRule.And, Strings.SuperFilter_And),
            new(FilterRule.Or, Strings.SuperFilter_Or)
        ];

        partial void OnFilterCategoryChanged(string value) => Categories.Refresh();

        partial void OnFilterParameterChanged(string value)
        {
            foreach (var categoryItem in CategoryItems)
                categoryItem.ParametersView.Refresh();
        }

        // Elements are grouped by category once, so that expanding a category asks Revit for nothing more.
        protected void LoadCategories(IEnumerable<Element> elements)
        {
            CategoryItems = elements
                .Where(e => e.Category != null)
                .GroupBy(e => e.Category.Id)
                .Select(g => new CategoryItem(g.First().Category, g.ToList(), IsParameterVisible))
                .OrderBy(c => c.Name, NaturalComparer.CurrentCultureIgnoreCase)
                .ToList();

            Categories = FilteredView.Create(CategoryItems, c => IsCategoryVisible((CategoryItem)c));
            SelectedCategories = FilteredView.Create(CategoryItems, c => ((CategoryItem)c).HasSelection, nameof(CategoryItem.HasSelection));
        }

        private bool IsCategoryVisible(CategoryItem categoryItem) =>
            FilterCategory.IsNullOrEmpty() || categoryItem.Name.Contains(FilterCategory, StringComparison.OrdinalIgnoreCase);

        private bool IsParameterVisible(ParameterItem parameterItem) =>
            parameterItem.IsPlaceholder
            || parameterItem.IsAll
            || FilterParameter.IsNullOrEmpty()
            || parameterItem.Name.Contains(FilterParameter, StringComparison.OrdinalIgnoreCase);

        [RelayCommand]
        private void Collapse()
        {
            foreach (var categoryItem in CategoryItems)
            {
                categoryItem.IsExpanded = false;
                foreach (var parameterItem in categoryItem.Parameters)
                    parameterItem.IsExpanded = false;
            }
        }

        [RelayCommand]
        private void ClearSelection()
        {
            foreach (var parameterItem in CategoryItems.SelectMany(c => c.Parameters).Where(p => p.IsSelected != false))
                parameterItem.IsSelected = false;
        }

        /// <summary>
        /// The elements of the ticked values. In a category, "Or" takes the elements of any ticked parameter, or the whole category
        /// with "All" ticked; "And" takes the elements that every ticked parameter has. The categories add up.
        /// </summary>
        protected HashSet<ElementId> GetFilteredElementIds()
        {
            var filteredIds = new HashSet<ElementId>();

            foreach (var (categoryItem, valueParameters) in GetConditions())
            {
                if (valueParameters.Count == 0)
                {
                    filteredIds.UnionWith(categoryItem.Elements.Select(e => e.Id));
                }
                else if (SelectedRule == FilterRule.Or)
                {
                    foreach (var parameterItem in valueParameters)
                        filteredIds.UnionWith(parameterItem.SelectedElementIds);
                }
                else
                {
                    var commonIds = new HashSet<ElementId>(valueParameters[0].SelectedElementIds);
                    foreach (var parameterItem in valueParameters.Skip(1))
                        commonIds.IntersectWith(parameterItem.SelectedElementIds);

                    filteredIds.UnionWith(commonIds);
                }
            }

            return filteredIds;
        }

        /// <summary>
        /// The categories with something ticked and the parameters whose values decide; none when the whole category is taken.
        /// </summary>
        protected IEnumerable<(CategoryItem Category, List<ParameterItem> ValueParameters)> GetConditions()
        {
            foreach (var categoryItem in CategoryItems.Where(c => c.HasSelection))
            {
                var parameters = categoryItem.Parameters.Where(p => p.IsSelected != false).ToList();
                var valueParameters = parameters.Where(p => !p.IsAll).ToList();

                var isWholeCategory = SelectedRule == FilterRule.Or && parameters.Any(p => p.IsAll);
                yield return (categoryItem, isWholeCategory ? [] : valueParameters);
            }
        }

        public event EventHandler CloseRequest;
        public void RaiseCloseRequest()
        {
            CloseRequest?.Invoke(this, EventArgs.Empty);
        }
    }
}
