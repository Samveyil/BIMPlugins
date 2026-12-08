using Autodesk.Revit.DB;
using BIMPlugins.Localization;

namespace BIMPlugins.Families.Classes
{
    public static class ParameterGroups
    {
#if R2022_OR_GREATER
        // The "Other" group has an empty identifier, which LabelUtils does not take.
        public static string GetLabel(ForgeTypeId group) => group.Empty() ? Strings.Families_OtherGroup : LabelUtils.GetLabelForGroup(group);
#else
        public static string GetLabel(BuiltInParameterGroup group) => LabelUtils.GetLabelFor(group);
#endif
    }
}
