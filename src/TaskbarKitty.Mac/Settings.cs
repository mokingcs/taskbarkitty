using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TaskbarKitty
{
    /// <summary>Remembers her choices in a small text file. Nothing needs admin rights.</summary>
    static class Settings
    {
        public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "TaskbarKitty");
        static readonly string file = Path.Combine(Folder, "settings.txt");
        static readonly Dictionary<string, string> all = Read();

        static Dictionary<string, string> Read()
        {
            try
            {
                return File.ReadAllLines(file).Select(l => l.Split('=', 2)).Where(p => p.Length == 2)
                           .GroupBy(p => p[0]).ToDictionary(g => g.Key, g => g.Last()[1]);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return new Dictionary<string, string>(); }
        }

        public static string Get(string name) { return all.TryGetValue(name, out string v) ? v : ""; }

        public static void Set(string name, string value)
        {
            all[name] = value.Replace("\n", " ").Replace("\r", " ");
            if (KittyApp.Testing) return;
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllLines(file + ".new", all.Select(p => p.Key + "=" + p.Value));
                File.Move(file + ".new", file, true);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }     // she still does as asked until she quits
        }

        public static int Number(string name, int fallback, int max) { return int.TryParse(Get(name), out int v) && v >= 0 && v <= max ? v : fallback; }
        public static bool On(string name, bool fallback = false) { return Number(name, fallback ? 1 : 0, 1) == 1; }
        public static void Set(string name, bool on) { Set(name, on ? "1" : "0"); }

        public static DateTime Born
        {
            get
            {
                if (!DateTime.TryParseExact(Get("Born"), "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out var day)) Set("Born", (day = DateTime.Today).ToString("yyyy-MM-dd"));
                return day;
            }
        }

        // ---- start at login: a small file that macOS reads when you log in ----

        static readonly string agent = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "LaunchAgents", "io.github.mokingcs.taskbarkitty.plist");

        public static bool StartAtLogin
        {
            get { return File.Exists(agent); }
            set
            {
                if (!value) { File.Delete(agent); return; }
                string app = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Environment.ProcessPath), "..", ".."));     // Name.app/Contents/MacOS/TaskbarKitty
                Directory.CreateDirectory(Path.GetDirectoryName(agent));
                File.WriteAllText(agent, "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n"
                    + "<plist version=\"1.0\"><dict><key>Label</key><string>io.github.mokingcs.taskbarkitty</string><key>RunAtLoad</key><true/>"
                    + "<key>ProgramArguments</key><array><string>/usr/bin/open</string><string>" + System.Security.SecurityElement.Escape(app) + "</string></array></dict></plist>\n");
            }
        }
    }
}
