using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ScrapeText
{
    /// <summary>User settings, kept in %AppData%\ScrapeText\settings.ini.</summary>
    sealed class Settings
    {
        public uint HotkeyMods = Native.MOD_CONTROL | Native.MOD_SHIFT;
        public Keys HotkeyKey = Keys.T;
        public string Language = "";          // "" = follow the Windows language list
        public bool ShowNotifications = true;
        public bool KeepLineBreaks = true;

        static string FilePath
        {
            get
            {
                string folder = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(folder, "ScrapeText", "settings.ini");
            }
        }

        public static Settings Load()
        {
            Settings s = new Settings();
            try
            {
                if (!File.Exists(FilePath)) return s;

                var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0) values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }

                string v;
                uint mods;
                int key;
                if (values.TryGetValue("hotkey_mods", out v) && uint.TryParse(v, out mods)) s.HotkeyMods = mods;
                if (values.TryGetValue("hotkey_key", out v) && int.TryParse(v, out key)) s.HotkeyKey = (Keys)key;
                if (values.TryGetValue("language", out v)) s.Language = v;
                if (values.TryGetValue("notifications", out v)) s.ShowNotifications = v != "0";
                if (values.TryGetValue("line_breaks", out v)) s.KeepLineBreaks = v != "0";
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                var sb = new StringBuilder();
                sb.AppendLine("hotkey_mods=" + HotkeyMods.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("hotkey_key=" + ((int)HotkeyKey).ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("language=" + Language);
                sb.AppendLine("notifications=" + (ShowNotifications ? "1" : "0"));
                sb.AppendLine("line_breaks=" + (KeepLineBreaks ? "1" : "0"));
                File.WriteAllText(FilePath, sb.ToString());
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>Turns a hotkey into text such as "Ctrl + Shift + T".</summary>
    static class HotkeyText
    {
        public static string Format(uint mods, Keys key)
        {
            var sb = new StringBuilder();
            if ((mods & Native.MOD_CONTROL) != 0) sb.Append("Ctrl + ");
            if ((mods & Native.MOD_ALT) != 0) sb.Append("Alt + ");
            if ((mods & Native.MOD_SHIFT) != 0) sb.Append("Shift + ");
            sb.Append(KeyName(key));
            return sb.ToString();
        }

        static string KeyName(Keys key)
        {
            if (key >= Keys.D0 && key <= Keys.D9) return ((char)('0' + (key - Keys.D0))).ToString();
            if (key >= Keys.NumPad0 && key <= Keys.NumPad9) return "Num " + (key - Keys.NumPad0);
            return key.ToString();
        }
    }

    /// <summary>The "Start with Windows" entry in the current user's Run key.</summary>
    static class Startup
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ValueName = "ScrapeText";

        static string Command
        {
            get { return "\"" + Application.ExecutablePath + "\" --silent"; }
        }

        public static bool IsEnabled()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, false))
            {
                if (key == null) return false;
                string value = key.GetValue(ValueName) as string;
                return string.Equals(value, Command, StringComparison.OrdinalIgnoreCase);
            }
        }

        public static void SetEnabled(bool enabled)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enabled) key.SetValue(ValueName, Command);
                else key.DeleteValue(ValueName, false);
            }
        }
    }
}
