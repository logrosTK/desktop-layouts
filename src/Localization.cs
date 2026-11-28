using System;
using System.Globalization;
using System.Linq;

namespace DesktopLayouts
{
    internal static class Localization
    {
        public static bool English { get; private set; }

        public static void Initialize(string[] arguments)
        {
            English = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "zh";
            if (arguments.Contains("--language=zh", StringComparer.OrdinalIgnoreCase))
                English = false;
            else if (arguments.Contains("--language=en", StringComparer.OrdinalIgnoreCase))
                English = true;
        }

        public static string Text(string chinese, string english)
        {
            return English ? english : chinese;
        }

        public static string LayoutName(string name)
        {
            switch (name)
            {
                case "单屏": return Text(name, "Single screen");
                case "外接 A": return Text(name, "External A");
                case "外接 B": return Text(name, "External B");
                case "外接 C": return Text(name, "External C");
                case "备用 1": return Text(name, "Spare 1");
                case "备用 2": return Text(name, "Spare 2");
                default: return name;
            }
        }
    }
}
