using System.Globalization;
using System.Resources;
using System.Runtime.CompilerServices;

namespace BIMPlugins.Localization
{
    /// <summary>
    /// The texts of the add-in: in English, or in Russian when Revit is in Russian.
    /// </summary>
    /// <remarks>
    /// Both languages are in the add-in's own dll (Strings.ru.resx is built WithCulture="false"), so there is no ru\ folder
    /// to deploy. A text added to the .resx files needs its property here too.
    /// </remarks>
    public static class Strings
    {
        private static readonly ResourceManager English = new("BIMPlugins.Localization.Strings", typeof(Strings).Assembly);
        private static readonly ResourceManager Russian = new("BIMPlugins.Localization.Strings.ru", typeof(Strings).Assembly);

        /// <summary>Set at startup from the language of Revit.</summary>
        public static bool IsRussian { get; set; }

        // A text missing in Russian is shown in English. Line breaks are a bare LF, as the ribbon wants them.
        private static string Get([CallerMemberName] string name = null) =>
            ((IsRussian ? Russian.GetString(name, CultureInfo.InvariantCulture) : null) ?? English.GetString(name, CultureInfo.InvariantCulture))
                .Replace("\r\n", "\n");

        public static string Ribbon_SheetsPanel => Get();
        public static string Ribbon_WhereIsView => Get();
        public static string Ribbon_WhereIsViewTip => Get();
        public static string Ribbon_CopySheets => Get();
        public static string Ribbon_CopySheetsTip => Get();
        public static string Ribbon_SheetsNumbering => Get();
        public static string Ribbon_SheetsNumberingTip => Get();
        public static string Ribbon_SpecificationSchedule => Get();
        public static string Ribbon_SpecificationScheduleTip => Get();
        public static string Ribbon_CommonPanel => Get();
        public static string Ribbon_WhoDid => Get();
        public static string Ribbon_WhoDidTip => Get();
        public static string Ribbon_Rotate => Get();
        public static string Ribbon_RotateTip => Get();
        public static string Ribbon_SuperFilter => Get();
        public static string Ribbon_SuperFilterTip => Get();
        public static string Ribbon_Sum => Get();
        public static string Ribbon_SumTip => Get();
        public static string Ribbon_Mirror => Get();
        public static string Ribbon_MirrorTip => Get();
        public static string Ribbon_ViewSettings => Get();
        public static string Ribbon_ViewSettingsTip => Get();
        public static string Ribbon_FaceArea => Get();
        public static string Ribbon_FaceAreaTip => Get();
        public static string Ribbon_FastSelect => Get();
        public static string Ribbon_FastSelectTip => Get();
        public static string Ribbon_ClashPanel => Get();
        public static string Ribbon_ClashViewer => Get();
        public static string Ribbon_ClashViewerTip => Get();
        public static string Ribbon_ViewsPanel => Get();
        public static string Ribbon_ColourFilter => Get();
        public static string Ribbon_ColourFilterTip => Get();
        public static string Ribbon_ImageFromLegend => Get();
        public static string Ribbon_ImageFromLegendTip => Get();
        public static string Ribbon_SectionBox => Get();
        public static string Ribbon_SectionBoxTip => Get();
        public static string Ribbon_CropBox => Get();
        public static string Ribbon_CropBoxTip => Get();
        public static string Ribbon_ActivateById => Get();
        public static string Ribbon_ActivateByIdTip => Get();
        public static string Ribbon_ParametersPanel => Get();
        public static string Ribbon_SetParameterValue => Get();
        public static string Ribbon_SetParameterValueTip => Get();
        public static string Ribbon_CopyProperties => Get();
        public static string Ribbon_CopyPropertiesTip => Get();
        public static string Ribbon_Numerate => Get();
        public static string Ribbon_NumerateTip => Get();
        public static string Ribbon_LevelsPanel => Get();
        public static string Ribbon_MoveLevel => Get();
        public static string Ribbon_MoveLevelTip => Get();
        public static string Ribbon_SetNewLevel => Get();
        public static string Ribbon_SetNewLevelTip => Get();
        public static string Ribbon_DocsPanel => Get();
        public static string Ribbon_RSNInfo => Get();
        public static string Ribbon_RSNInfoTip => Get();
        public static string Ribbon_Relinquish => Get();
        public static string Ribbon_RelinquishTip => Get();
        public static string Ribbon_CloseDocs => Get();
        public static string Ribbon_CloseDocsTip => Get();
        public static string Ribbon_FamiliesPanel => Get();
        public static string Ribbon_SaveFamily => Get();
        public static string Ribbon_SaveFamilyTip => Get();
        public static string Ribbon_BindParameters => Get();
        public static string Ribbon_BindParametersTip => Get();
        public static string Ribbon_FamilyChecker => Get();
        public static string Ribbon_FamilyCheckerTip => Get();
        public static string Run => Get();
        public static string CollapseAll => Get();
        public static string Sheets => Get();
        public static string Sheets_NoSheets => Get();
        public static string Sheets_All => Get();
        public static string Sheets_SchedulePrefix => Get();
        public static string CopySheets_Title => Get();
        public static string CopySheets_Search => Get();
        public static string CopySheets_CopyName => Get();
        public static string CopySheets_General => Get();
        public static string CopySheets_Content => Get();
        public static string CopySheets_Views => Get();
        public static string CopySheets_Schedules => Get();
        public static string CopySheets_Legends => Get();
        public static string CopySheets_Text => Get();
        public static string CopySheets_Annotations => Get();
        public static string CopySheets_DetailLines => Get();
        public static string CopySheets_Additional => Get();
        public static string CopySheets_CopySchedules => Get();
        public static string CopySheets_CopyLegends => Get();
        public static string CopySheets_Numbering => Get();
        public static string CopySheets_NumberPosition => Get();
        public static string CopySheets_Start => Get();
        public static string CopySheets_End => Get();
        public static string CopySheets_SheetSettings => Get();
        public static string CopySheets_CopyTitleBlock => Get();
        public static string CopySheets_NumberPrefix => Get();
        public static string CopySheets_NamePrefix => Get();
        public static string CopySheets_Number => Get();
        public static string CopySheets_Name => Get();
        public static string CopySheets_NumberSuffix => Get();
        public static string CopySheets_NameSuffix => Get();
        public static string CopySheets_ViewSettings => Get();
        public static string CopySheets_ViewDuplicate => Get();
        public static string CopySheets_CropView => Get();
        public static string CopySheets_CropRegionVisible => Get();
        public static string CopySheets_AnnotationCrop => Get();
        public static string CopySheets_NoneSelected => Get();
        public static string CopySheets_Progress => Get();
        public static string CopySheets_NoTitleBlock => Get();
        public static string CopySheets_AnnotationsError => Get();
        public static string CopySheets_TextError => Get();
        public static string CopySheets_LinesError => Get();
        public static string CopySheets_NotAllCopied => Get();
        public static string Numbering_Title => Get();
        public static string Numbering_InvisibleCharsTip => Get();
        public static string Numbering_SourceNumberTip => Get();
        public static string Numbering_ParameterNumberTip => Get();
        public static string Numbering_Settings => Get();
        public static string Numbering_Group => Get();
        public static string Numbering_SelectGroup => Get();
        public static string Numbering_Sheets => Get();
        public static string Numbering_ScopeGroup => Get();
        public static string Numbering_ScopeChecked => Get();
        public static string Numbering_ScopeFromChecked => Get();
        public static string Numbering_NewNumbers => Get();
        public static string Numbering_Prefix => Get();
        public static string Numbering_Suffix => Get();
        public static string Numbering_LeadingZeros => Get();
        public static string Numbering_Example => Get();
        public static string Numbering_ExampleText => Get();
        public static string Numbering_NumberLength => Get();
        public static string Numbering_Shift => Get();
        public static string Numbering_Increase => Get();
        public static string Numbering_Decrease => Get();
        public static string Numbering_AddInvisible => Get();
        public static string Numbering_AddInvisibleTip => Get();
        public static string Numbering_WriteToParameter => Get();
        public static string Numbering_SelectParameter => Get();
        public static string Numbering_Legend => Get();
        public static string Numbering_LegendSourceSample => Get();
        public static string Numbering_LegendSource => Get();
        public static string Numbering_LegendParameter => Get();
        public static string Numbering_LegendNewSample => Get();
        public static string Numbering_LegendNew => Get();
        public static string Numbering_LegendInvisible => Get();
        public static string Numbering_LegendTaken => Get();
        public static string Numbering_NoneChecked => Get();
        public static string Numbering_NumbersTaken => Get();
        public static string Numbering_Progress => Get();
        public static string Numbering_Done => Get();
    }
}
