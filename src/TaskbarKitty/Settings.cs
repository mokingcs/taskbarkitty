using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TaskbarKitty
{
    /// <summary>Remembers her choices in the current user's registry. Nothing needs admin rights.</summary>
    static class Settings
    {
        const string Key = @"Software\TaskbarKitty";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "TaskbarKitty";

        /// <summary>0 by season, 1 none, 2 winter, 3 summer, 4 autumn.</summary>
        public static int Hat { get { return Get("Hat", 0, 4); } set { Set("Hat", value); } }
        /// <summary>0 small, 1 normal, 2 big.</summary>
        public static int Size { get { return Get("Size", 1, 2); } set { Set("Size", value); } }

        public static bool StartWithWindows
        {
            get
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                    return k != null && string.Equals(k.GetValue(RunName) as string, Command, StringComparison.OrdinalIgnoreCase);
            }
            set
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                    if (value) k.SetValue(RunName, Command); else k.DeleteValue(RunName, false);
            }
        }

        static string Command { get { return "\"" + Application.ExecutablePath + "\""; } }

        static int Get(string name, int fallback, int max)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Key))
                return k != null && k.GetValue(name) is int v && v >= 0 && v <= max ? v : fallback;
        }

        static void Set(string name, int value)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Key)) k.SetValue(name, value);
        }
    }
}
