using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TaskbarKitty
{
    /// <summary>Remembers her choices in the current user's registry. Nothing needs admin rights.</summary>
    static class Settings
    {
        static readonly string Key = Program.Testing ? @"Software\TaskbarKitty.Test" : @"Software\TaskbarKitty";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "TaskbarKitty";

        /// <summary>0 by season, 1 none, 2 winter, 3 summer, 4 autumn, 5 witch, 6 party, 7 bow, 8 crown, 9 flower wreath, 10 graduate's cap.</summary>
        public static int Hat { get { return Get("Hat", 0, CatArt.LastChoice); } set { Set("Hat", value); } }
        /// <summary>Follows the first cat's until you choose one.</summary>
        public static int SecondHat { get { int v = Get("SecondHat", -1, CatArt.LastChoice); return v >= 0 ? v : Hat; } set { Set("SecondHat", value); } }
        /// <summary>Until you choose, as Windows itself: no animations, no running about.</summary>
        public static bool Calm { get { string v = Get("Calm"); return v == "" ? !Program.Testing && Native.LessMotion : v == "1"; } set { Set("Calm", value ? "1" : "0"); } }
        public static int Size
        {
            get { int v = Get("CatSize", 0, CatArt.Largest); return v >= CatArt.Smallest ? v : CatArt.SizeWas(Get("Size", 1, 2)); }
            set { Set("CatSize", value); }
        }

        /// <summary>Which cat, remembered by name so that adding another does not change the choice.</summary>
        public static int Cat { get { return Math.Max(0, Array.IndexOf(CatArt.Cats, Get("Cat"))); } set { Set("Cat", CatArt.Cats[value]); } }
        public static int SecondLook { get { int i = Array.IndexOf(CatArt.Cats, Get("SecondLook")); return i >= 0 ? i : CatArt.Beside(Cat); } set { Set("SecondLook", CatArt.Cats[value]); } }
        public static bool StayOnTaskbar { get { return Get("StayOnTaskbar", 0, 1) == 1; } set { Set("StayOnTaskbar", value ? 1 : 0); } }
        public static bool Pounce { get { return Get("Pounce", 1, 1) == 1; } set { Set("Pounce", value ? 1 : 0); } }
        public static bool Sounds { get { return Get("Sounds", 0, 1) == 1; } set { Set("Sounds", value ? 1 : 0); } }
        public static bool BreakReminder { get { return Get("BreakReminder", 0, 1) == 1; } set { Set("BreakReminder", value ? 1 : 0); } }
        public static bool SecondCat { get { return Get("SecondCat", 0, 1) == 1; } set { Set("SecondCat", value ? 1 : 0); } }
        /// <summary>Her bed is a cardboard box.</summary>
        public static bool Box { get { return Get("Box", 0, 1) == 1; } set { Set("Box", value ? 1 : 0); } }
        public static bool AutoUpdate { get { return Get("AutoUpdate", 1, 1) == 1; } set { Set("AutoUpdate", value ? 1 : 0); } }

        /// <summary>Where her bed is, or null when it is put away.</summary>
        public static System.Drawing.Point? Bed
        {
            get
            {
                var at = Get("Bed").Split(',');
                return at.Length == 2 && int.TryParse(at[0], out int x) && int.TryParse(at[1], out int y) ? new System.Drawing.Point(x, y) : (System.Drawing.Point?)null;
            }
            set { Set("Bed", value == null ? "" : value.Value.X + "," + value.Value.Y); }
        }

        /// <summary>The day she moved in, which is her birthday.</summary>
        public static DateTime Born
        {
            get
            {
                if (DateTime.TryParseExact(Get("Born"), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var day)) return day;
                Set("Born", DateTime.Today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
                return DateTime.Today;
            }
        }

        /// <summary>What she is called, or empty.</summary>
        public static string Name { get { return Get("Name"); } set { Set("Name", value); } }
        public static string SecondName { get { return Get("SecondName"); } set { Set("SecondName", value); } }

        /// <summary>She stays out of sight until then.</summary>
        public static DateTime HiddenUntil
        {
            get { return long.TryParse(Get("HiddenUntil"), out long t) && t > 0 && t < DateTime.MaxValue.Ticks ? new DateTime(t) : DateTime.MinValue; }
            set { Set("HiddenUntil", value.Ticks.ToString()); }
        }

        /// <summary>The last version she told about, so that she says it once.</summary>
        public static string Announced { get { return Get("Announced"); } set { Set("Announced", value); } }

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

        public static string Get(string name)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Key)) return k?.GetValue(name) as string ?? "";
        }

        public static void Set(string name, string value)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Key)) k.SetValue(name, value);
        }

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
