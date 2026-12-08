using Autodesk.Revit.DB;
using BIMPlugins.ExtStorage.Extensions;
using BIMPlugins.Families.Classes;
using BIMPlugins.Localization;
using BIMPlugins.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace BIMPlugins.Families.WPF
{
    public partial class BindParametersVM : ObservableObject
    {
        private readonly Document _doc;

        public BindParametersVM(FamilyInstance familyInstance)
        {
            _doc = familyInstance.Document;
            var famManager = _doc.FamilyManager;
            var famParameters = famManager.Parameters
                .Cast<FamilyParameter>()
                .OrderBy(p => p.Definition.Name)
                .ToList();

            // The parameters of the instance, then of its type; the sort by group keeps that order inside a group.
            IEnumerable<BindParameterItem> GetItems(Element element, bool isType) => element.GetOrderedParameters()
                .Where(famManager.CanElementParameterBeAssociated)
                .Select(p => new BindParameterItem(p, famParameters.Where(fp => fp.GetParameterType() == p.GetParameterType()).ToList(),
                    famManager.GetAssociatedFamilyParameter(p), isType));

            Parameters = new(GetItems(familyInstance, false)
                .Concat(GetItems(familyInstance.Symbol, true))
                .OrderBy(p => p.ParameterGroup));
        }

        public ObservableCollection<BindParameterItem> Parameters { get; }

        [RelayCommand]
        private void BindByName()
        {
            foreach (var bindParamItem in Parameters.Where(p => p.BindParameter == null))
            {
                bindParamItem.BindParameter = bindParamItem.FamilyParameters
                    .FirstOrDefault(p => p.Definition.Name == bindParamItem.Parameter.Definition.Name);
            }
        }

        [RelayCommand]
        private void ClearBindings()
        {
            foreach (var bindParamItem in Parameters)
            {
                bindParamItem.BindParameter = null;
            }
        }

        // Only the changed bindings are set; one that Revit refuses is told at the end, the others stay set.
        [RelayCommand]
        private void Run()
        {
            var famManager = _doc.FamilyManager;
            var failed = new List<string>();

            using (var t = new Transaction(_doc, Strings.BindParameters_Title))
            {
                t.Start();

                foreach (var bindParamItem in Parameters.Where(p => p.IsChanged))
                {
                    try
                    {
                        famManager.AssociateElementParameterToFamilyParameter(bindParamItem.Parameter, bindParamItem.BindParameter);
                    }
                    catch (Exception ex) when (ex is Autodesk.Revit.Exceptions.ApplicationException or ArgumentException)
                    {
                        failed.Add($"{bindParamItem.Parameter.Definition.Name} → {bindParamItem.BindParameter?.Definition.Name ?? Strings.BindParameters_NoParameter}: {ex.Message}");
                    }
                }

                t.Commit();
            }

            RaiseCloseRequest();

            if (failed.Count > 0)
                ReportDialog.Show(failed, Strings.BindParameters_Failed);
        }

        public event EventHandler CloseRequest;
        public void RaiseCloseRequest()
        {
            CloseRequest?.Invoke(this, EventArgs.Empty);
        }
    }

    public partial class BindParameterItem(Parameter parameter, List<FamilyParameter> familyParameters, FamilyParameter bindParameter, bool isType)
        : ObservableObject
    {
        private readonly FamilyParameter _initialBindParameter = bindParameter;

        [ObservableProperty] private FamilyParameter _bindParameter = bindParameter;

        public bool IsType { get; } = isType;
        public Parameter Parameter { get; } = parameter;
        public string ParameterGroup { get; } = ParameterGroups.GetLabel(parameter.GetParameterGroup());
        public List<FamilyParameter> FamilyParameters { get; } = familyParameters;

        public bool IsChanged => !Equals(BindParameter?.Id, _initialBindParameter?.Id);
    }
}
