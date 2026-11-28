using System;
using Microsoft.Win32;

namespace DesktopLayouts
{
    internal static class LoginStartup
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "DesktopLayouts";

        public static bool IsEnabled(string executable)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
            {
                string command = key == null ? null : key.GetValue(ValueName) as string;
                return command != null && command.StartsWith("\"" + executable + "\" --background", StringComparison.OrdinalIgnoreCase);
            }
        }

        public static void SetEnabled(string executable, bool enabled)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enabled)
                {
                    string language = Localization.English ? "en" : "zh";
                    key.SetValue(ValueName, "\"" + executable + "\" --background --language=" + language, RegistryValueKind.String);
                }
                else if (IsEnabled(executable))
                {
                    key.DeleteValue(ValueName, false);
                }
            }
        }
    }
}
