using Autodesk.Revit.DB;
using BIMPlugins.ExtStorage.Extensions;
using BIMPlugins.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using System;

namespace BIMPlugins.Families.Classes
{
    public partial class ParameterItem : ObservableObject
    {
        [ObservableProperty] private bool _isSelected = true;
        [ObservableProperty] private int _modeIndex = 0;

        [ObservableProperty] private int _fixedValue;

        [ObservableProperty] private int _minValue = 10;
        [ObservableProperty] private int _maxValue = 1000;
        [ObservableProperty] private int _step = 10;

        [ObservableProperty] private string _values;

        public ParameterItem(FamilyParameter parameter)
        {
            Name = parameter.Definition.Name;
            Group = ParameterGroups.GetLabel(parameter.GetParameterGroup());

#if R2022_OR_GREATER
            IsYesNo = parameter.GetParameterType() == SpecTypeId.Boolean.YesNo;
            var isAngle = parameter.GetParameterType() == SpecTypeId.Angle;
#else
            IsYesNo = parameter.GetParameterType() == ParameterType.YesNo;
            var isAngle = parameter.GetParameterType() == ParameterType.Angle;
#endif
            FixedValue = IsYesNo ? 1 : 100;
            if (isAngle)
            {
                MinValue = 5;
                MaxValue = 87;
                FixedValue = 30;
            }
        }

        public string Name { get; }
        public string Group { get; }
        public bool IsYesNo { get; }

        // The table of the size_lookup this parameter is looked up by, and its column there: null when the table is not found.
        public FamilySizeTable FamilySizeTable { get; set; }
        public string TableName { get; set; }
        public int ColumnNumber { get; set; } = 1;

        public string[] GetListValues() => (Values ?? "").Split([' '], StringSplitOptions.RemoveEmptyEntries);

        // Why the values set for the mode cannot be used, or null.
        public string GetError() => ModeIndex switch
        {
            0 when !IsYesNo && Step <= 0 => string.Format(Strings.FamilyChecker_StepNotPositive, Name),
            0 when !IsYesNo && MinValue > MaxValue => string.Format(Strings.FamilyChecker_FromAboveTo, Name),
            2 when IsYesNo => string.Format(Strings.FamilyChecker_ListForYesNo, Name),
            2 when GetListValues().Length == 0 => string.Format(Strings.FamilyChecker_ListEmpty, Name),
            _ => null,
        };
    }
}
