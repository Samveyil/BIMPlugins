using Autodesk.Revit.UI;
using System.Globalization;

namespace BIMPlugins.Localization
{
    public static class StringsCulture
    {
        /// <summary>
        /// The texts follow the language of Revit: Russian in a Russian Revit, English in any other.
        /// </summary>
        public static void Apply(UIControlledApplication application)
        {
            var culture = new CultureInfo(application.ControlledApplication.Language == Autodesk.Revit.ApplicationServices.LanguageType.Russian ? "ru" : "en");
            Strings.Culture = culture;
            BIMPlugins.Windows.Properties.Resources.Culture = culture;
        }
    }
}
