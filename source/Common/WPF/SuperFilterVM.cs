using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BIMPlugins.Classes;
using BIMPlugins.ExtStorage;
using BIMPlugins.ExtStorage.Extensions;
using BIMPlugins.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Linq;

namespace BIMPlugins.Common.WPF
{
    public partial class SuperFilterVM : ParameterFilterVM
    {
        [ObservableProperty] private SelectionScope _selectedScope;

        private readonly UIDocument _uiDoc;
        private List<ElementId> _elementIds = [];

        public IReadOnlyList<Option<SelectionScope>> Scopes { get; } =
        [
            new(SelectionScope.WholeModel, Strings.SuperFilter_ScopeWholeModel),
            new(SelectionScope.ActiveView, Strings.SuperFilter_ScopeActiveView),
            new(SelectionScope.Selection, Strings.SuperFilter_ScopeSelection)
        ];

        public SuperFilterVM()
        {
            _uiDoc = RevitAPI.UIDocument;

            // The field, not the property: the property would load the categories a second time.
            _selectedScope = _uiDoc.Selection.GetElementIds().Count != 0
                ? SelectionScope.Selection
                : SelectionScope.WholeModel;

            LoadElements();
        }

        partial void OnSelectedScopeChanged(SelectionScope value) => LoadElements();

        private void LoadElements()
        {
            var doc = _uiDoc.Document;

            var elements = SelectedScope == SelectionScope.Selection
                ? _uiDoc.ToSelectedElements()
                    .Where(e => e.Category != null)
                    .ToList()
                : (SelectedScope == SelectionScope.WholeModel
                        ? new FilteredElementCollector(doc)
                        : new FilteredElementCollector(doc, doc.ActiveView.Id))
                    .WhereElementIsNotElementType()
                    .Where(e => e.Category?.CategoryType is CategoryType.Model or CategoryType.Annotation)
                    .ToList();

            _elementIds = elements.Select(e => e.Id).ToList();
            LoadCategories(elements);
        }

        [RelayCommand]
        private void Run(FilterAction action)
        {
            RaiseCloseRequest();

            var filteredIds = GetFilteredElementIds();

            switch (action)
            {
                case FilterAction.Select:
                    _uiDoc.Selection.SetElementIds(filteredIds);
                    break;

                case FilterAction.Exclude:
                    _uiDoc.Selection.SetElementIds(_elementIds.Where(id => !filteredIds.Contains(id)).ToList());
                    break;

                case FilterAction.Isolate when filteredIds.Count != 0:
                    ChangeActiveView(Strings.SuperFilter_IsolateTransaction, view => view.IsolateElementsTemporary(filteredIds));
                    break;

                case FilterAction.Hide when filteredIds.Count != 0:
                    ChangeActiveView(Strings.SuperFilter_HideTransaction, view => view.HideElementsTemporary(filteredIds));
                    break;
            }
        }

        private void ChangeActiveView(string transactionName, Action<View> change)
        {
            var doc = _uiDoc.Document;

            using (Transaction t = new Transaction(doc, transactionName))
            {
                t.Start();
                change(doc.ActiveView);
                t.Commit();
            }
        }
    }
}
