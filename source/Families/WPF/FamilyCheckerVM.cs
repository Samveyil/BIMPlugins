using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BIMPlugins.ExtStorage;
using BIMPlugins.ExtStorage.Extensions;
using BIMPlugins.ExtStorage.Extensions.UtilsExtensions;
using BIMPlugins.Families.Classes;
using BIMPlugins.Localization;
using BIMPlugins.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;

namespace BIMPlugins.Families.WPF
{
    public partial class FamilyCheckerVM : ObservableObject
    {
        [ObservableProperty] private ObservableCollection<ParameterItem> _selectedItems = [];

        [ObservableProperty] private int _testsCount = 15;
        [ObservableProperty] private int _generatedCount = 15;
        [ObservableProperty] private int _testIndex = 1;
        [ObservableProperty] private bool _isGenerated = false;
        [ObservableProperty] private string _errorText;

        private readonly Document _doc;
        private readonly FamilyInstance _famInst;

        // The line of a line-based family as it was placed: its Length moves the end of the line.
        private readonly Line _line;

        private readonly ExternalEvent _exEvent;
        private readonly List<Dictionary<string, object>> _tests = [];

        // Opens the family for editing to read its parameters and lookup tables; the family must be editable.
        public FamilyCheckerVM(FamilyInstance famInst)
        {
            _doc = famInst.Document;
            _famInst = famInst;
            _line = famInst.ToLine();
            _exEvent = RevitAPI.CreateExtEvent(this, vm => vm.SetParameters());

            var famDoc = _doc.EditFamily(famInst.Symbol.Family);
            try
            {
                var famParameters = famDoc.FamilyManager.GetParameters();

                Parameters = new(famParameters
                    .Where(p => (p.StorageType == StorageType.Integer || p.StorageType == StorageType.Double) && !p.IsDeterminedByFormula && p.Formula.IsNullOrEmpty())
                    .Select(p => new ParameterItem(p))
                    .OrderBy(p => p.Group));

                ReadSizeTables(famDoc, famParameters);
            }
            finally
            {
                famDoc.Close(false);
            }
        }

        public ObservableCollection<ParameterItem> Parameters { get; }

        // The parameters looked up by size_lookup(table, column, default, lookup1, lookup2, ...) take the table mode:
        // lookup N is column N of the table, column 0 being the row names.
        private void ReadSizeTables(Document famDoc, IList<FamilyParameter> famParameters)
        {
            var tableManager = FamilySizeTableManager.GetFamilySizeTableManager(famDoc, new ElementId(BuiltInParameter.RBS_LOOKUP_TABLE_NAME))
                ?? FamilySizeTableManager.GetFamilySizeTableManager(famDoc, famDoc.OwnerFamily.Id);
            var items = Parameters
                .GroupBy(p => p.Name)
                .ToDictionary(g => g.Key, g => g.First());

            foreach (var formula in famParameters.Select(p => p.Formula).Where(f => !f.IsNullOrEmpty()))
            {
                foreach (var args in GetSizeLookups(formula).Where(a => a.Count > 3))
                {
                    var tableName = GetTableName(args[0]);
                    var table = tableName.IsNullOrEmpty() ? null : tableManager?.GetSizeTable(tableName);

                    for (int i = 3; i < args.Count; i++)
                    {
                        if (!items.TryGetValue(args[i], out var item))
                            continue;

                        item.ModeIndex = 3;
                        item.TableName = tableName;
                        item.ColumnNumber = i - 2;
                        item.FamilySizeTable = table != null && item.ColumnNumber < table.NumberOfColumns ? table : null;
                    }
                }
            }
        }

        // The table is named in quotes, or by a text parameter of the family.
        private string GetTableName(string arg)
        {
            if (arg.Length > 1 && arg.StartsWith("\"") && arg.EndsWith("\""))
                return arg.Substring(1, arg.Length - 2);

            return (_famInst.LookupParameter(arg) ?? _famInst.Symbol.LookupParameter(arg))?.AsString();
        }

        // The arguments of every size_lookup in the formula, nested ones included; commas inside quotes
        // or inner parentheses do not split them.
        private static IEnumerable<List<string>> GetSizeLookups(string formula)
        {
            const string name = "size_lookup";

            for (var index = formula.IndexOf(name, StringComparison.OrdinalIgnoreCase); index >= 0;
                 index = formula.IndexOf(name, index + name.Length, StringComparison.OrdinalIgnoreCase))
            {
                var i = index + name.Length;
                while (i < formula.Length && char.IsWhiteSpace(formula[i]))
                    i++;

                if (i >= formula.Length || formula[i] != '(')
                    continue;

                var args = new List<string>();
                var start = i + 1;
                var depth = 0;
                var inQuotes = false;

                for (i = start; i < formula.Length; i++)
                {
                    var c = formula[i];
                    if (c == '"')
                        inQuotes = !inQuotes;
                    else if (inQuotes)
                        continue;
                    else if (c == '(')
                        depth++;
                    else if (c == ')' && depth > 0)
                        depth--;
                    else if (c == ',' && depth == 0 || c == ')')
                    {
                        args.Add(formula.Substring(start, i - start).Trim());
                        start = i + 1;

                        if (c == ')')
                            break;
                    }
                }

                if (i < formula.Length)
                    yield return args;
            }
        }

        [RelayCommand]
        private void RemoveParameter(ParameterItem parameterItem)
        {
            if (SelectedItems.Count > 1)
                foreach (ParameterItem item in SelectedItems.ToList())
                    Parameters.Remove(item);

            Parameters.Remove(parameterItem);
        }

        [RelayCommand]
        private void RemoveParameterGroup(string parameterGroup)
        {
            foreach (var parameterItem in Parameters.Where(p => p.Group == parameterGroup).ToList())
                Parameters.Remove(parameterItem);
        }

        [RelayCommand]
        private void CheckParameter(ParameterItem parameterItem)
        {
            var check = parameterItem.IsSelected;

            if (SelectedItems.Count > 1)
                foreach (ParameterItem item in SelectedItems)
                    item.IsSelected = check;
        }

        partial void OnTestIndexChanged(int value) => _exEvent.Raise();

        // The parameters of every lookup table take their values from one row of it, chosen at random
        // among the rows where all of them have a value.
        [RelayCommand]
        private void GenerateTests()
        {
            var parameterItems = Parameters
                .Where(p => p.IsSelected)
                .ToList();

            var errors = parameterItems
                .Select(p => p.GetError())
                .Where(e => e != null)
                .ToList();

            if (TestsCount < 1)
                errors.Insert(0, Strings.FamilyChecker_TestCountNotPositive);

            var tables = parameterItems
                .Where(p => p.ModeIndex == 3 && p.FamilySizeTable != null)
                .GroupBy(p => p.TableName)
                .Select(g => (Items: g.ToList(), Rows: Enumerable.Range(1, Math.Max(0, g.First().FamilySizeTable.NumberOfRows - 1))
                    .Where(row => g.All(p => !p.FamilySizeTable.AsValueString(row, p.ColumnNumber).IsNullOrEmpty()))
                    .ToList()))
                .ToList();

            errors.AddRange(tables
                .Where(t => t.Rows.Count == 0)
                .Select(t => string.Format(Strings.FamilyChecker_NoTableRows, t.Items[0].TableName)));

            if (errors.Count > 0)
            {
                ReportDialog.Show(errors, Strings.FamilyChecker_NotCreated);
                return;
            }

            _tests.Clear();
            for (int i = 0; i < TestsCount; i++)
            {
                var values = new Dictionary<string, object>();

                foreach (var paramItem in parameterItems)
                {
                    switch (paramItem.ModeIndex)
                    {
                        case 0:
                            values[paramItem.Name] = paramItem.IsYesNo
                                ? RandomValueGenerator.GenerateRandomBool()
                                : RandomValueGenerator.GenerateRandomInt(paramItem.MinValue, paramItem.MaxValue, paramItem.Step);
                            break;

                        case 1:
                            values[paramItem.Name] = paramItem.FixedValue;
                            break;

                        case 2:
                            values[paramItem.Name] = RandomValueGenerator.GetRandomItem(paramItem.GetListValues());
                            break;
                    }
                }

                foreach (var (items, rows) in tables)
                {
                    var row = RandomValueGenerator.GetRandomItem(rows);
                    foreach (var paramItem in items)
                        values[paramItem.Name] = paramItem.FamilySizeTable.AsValueString(row, paramItem.ColumnNumber);
                }

                _tests.Add(values);
            }

            GeneratedCount = TestsCount;
            IsGenerated = true;

            if (TestIndex != 1)
                TestIndex = 1;
            else
                _exEvent.Raise();
        }

        // Runs in the Revit API context; what could not be set is shown under the slider.
        private void SetParameters()
        {
            if (TestIndex < 1 || TestIndex > _tests.Count)
                return;

            if (!_famInst.IsValidObject)
            {
                ErrorText = Strings.FamilyChecker_InstanceDeleted;
                return;
            }

            try
            {
                var failed = new List<string>();

                using (var t = new Transaction(_doc, Strings.FamilyChecker_SetTransaction))
                {
                    t.Start();

                    foreach (var kvp in _tests[TestIndex - 1])
                    {
                        if (!SetParameter(kvp.Key, kvp.Value))
                            failed.Add($"{kvp.Key} = {kvp.Value}");
                    }

                    t.Commit();
                }

                ErrorText = failed.Count == 0 ? null : string.Format(Strings.FamilyChecker_SetFailed, string.Join("; ", failed));
            }
            catch (Exception ex)
            {
                ErrorText = ex.Message;
            }
        }

        private bool SetParameter(string name, object value)
        {
            var param = _famInst.LookupParameter(name) ?? _famInst.Symbol.LookupParameter(name);
            if (param == null)
                return false;

            if (param.StorageType != StorageType.Double)
                return param.SetValue(value);

            if (!TryToDouble(value, out var number))
                return false;

            number = number.FromUnit(param.GetUnitType());

            if ((param.Definition as InternalDefinition)?.BuiltInParameter != BuiltInParameter.FAMILY_LINE_LENGTH_PARAM || _line == null)
                return param.SetValue(number);

            if (number <= _doc.Application.ShortCurveTolerance)
                return false;

            var start = _line.GetEndPoint(0);
            ((LocationCurve)_famInst.Location).Curve = Line.CreateBound(start, start + _line.Direction * number);
            return true;
        }

        // A number from a whole number or text: lookup tables and lists may use a comma as the decimal separator.
        private static bool TryToDouble(object value, out double number)
        {
            if (value is int integer)
            {
                number = integer;
                return true;
            }

            return double.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim().Replace(',', '.'),
                NumberStyles.Float, CultureInfo.InvariantCulture, out number);
        }
    }
}
