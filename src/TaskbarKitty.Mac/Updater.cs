using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace TaskbarKitty
{
    /// <summary>Swaps the app for the newest release on GitHub, then starts it again. Uses only tools every Mac has.</summary>
    static class Updater
    {
        const string Latest = "https://api.github.com/repos/mokingcs/taskbarkitty/releases/latest", Zip = "TaskbarKitty-mac.zip";

        /// <summary>The app she runs from, or null when she isn't in one, as while building her.</summary>
        public static readonly string App = FindApp();

        static string FindApp()
        {
            string app = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Environment.ProcessPath), "..", ".."));     // Name.app/Contents/MacOS/TaskbarKitty
            return app.EndsWith(".app", StringComparison.Ordinal) ? app : null;
        }

        static string Old { get { return App + ".old"; } }
        static string Workshop { get { return Path.Combine(Path.GetDirectoryName(App), ".TaskbarKitty-update"); } }

        /// <returns>The version now in place, or null when there is no newer one.</returns>
        /// <param name="problem">Something the user has to do themself, or null. Being offline is not a problem.</param>
        public static string Run(Version current, out string problem)
        {
            problem = null;
            if (App == null) return null;
            Release release = null;
            string found = "failed";
            Release.State = "checking";
            try
            {
                string json = Path.GetTempFileName();
                try
                {
                    if (!Tool("/usr/bin/curl", "-fsSL", "--proto", "=https", "--max-time", "60", "-A", "TaskbarKitty", "-o", json, Latest)) return null;
                    using (var s = File.OpenRead(json)) release = Release.Newer(s, current, Zip);
                }
                finally { File.Delete(json); }
                if (release == null) { found = "latest"; return null; }
                found = "newer";

                // macOS runs an app that was never moved out of Downloads from a hidden place where nothing can be changed.
                if (App.Contains("/AppTranslocation/")) { problem = "Move me to the Applications folder, and I can update myself to " + release.Version + "."; return null; }

                Clear(Workshop);
                Directory.CreateDirectory(Workshop);
                string zip = Path.Combine(Workshop, Zip);
                if (!Tool("/usr/bin/curl", "-fsSL", "--proto", "=https", "--proto-redir", "=https", "--max-time", "600", "-A", "TaskbarKitty", "-o", zip, release.Url)) return null;
                if (!release.Matches(File.ReadAllBytes(zip))) return null;
                if (!Install(zip, current)) return null;
                found = "ready";
                return release.Version.ToString();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                if (release != null) problem = "Version " + release.Version + " is out, but I can't replace myself here. Please download it from GitHub.";
                return null;
            }
            catch (Exception e) when (e is System.Xml.XmlException || e is FormatException) { return null; }        // not an answer from GitHub
            finally { Clear(Workshop); Release.State = found; }
        }

        /// <summary>Fetches an address, or throws an IOException.</summary>
        public static byte[] Fetch(string url)
        {
            string file = Path.GetTempFileName();
            try
            {
                if (!Tool("/usr/bin/curl", "-fsSL", "--proto", "=https", "--max-time", "30", "-A", "TaskbarKitty", "-o", file, url)) throw new IOException("no answer");
                return File.ReadAllBytes(file);
            }
            finally { File.Delete(file); }
        }

        /// <summary>Sends something to your own server, or throws an IOException that says what went wrong.</summary>
        public static byte[] Post(string url, string key, byte[] letter)
        {
            string from = Path.GetTempFileName(), to = Path.GetTempFileName();
            try
            {
                File.WriteAllBytes(from, letter);
                // The key goes in by the back door: anyone on this Mac can see what a program was started with.
                var info = new ProcessStartInfo("/usr/bin/curl") { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
                foreach (string a in new[] { "-q", "-sS", "--proto", "=https,http", "--max-time", "30", "-A", "TaskbarKitty", "-H", "Content-Type: text/plain", "--data-binary", "@" + from, "-o", to, "-w", "%{http_code}", "-K", "-", url }) info.ArgumentList.Add(a);
                using (var p = Process.Start(info))
                {
                    p.StandardInput.Write("header = \"Authorization: Bearer " + key + "\"\n");
                    p.StandardInput.Close();
                    string code = p.StandardOutput.ReadToEnd();
                    p.WaitForExit();
                    if (code == "401") throw new IOException("it doesn't know this link");
                    if (code == "404") throw new IOException(Room.NothingThere);
                    if (p.ExitCode != 0 || code != "200") throw new IOException("no answer");
                }
                return File.ReadAllBytes(to);
            }
            finally { File.Delete(from); File.Delete(to); }
        }

        static bool Install(string zip, Version current)
        {
            string unpacked = Path.Combine(Workshop, "new");
            if (!Tool("/usr/bin/ditto", "-x", "-k", zip, unpacked)) return false;
            string app = Directory.GetDirectories(unpacked, "*.app").SingleOrDefault();
            if (app == null || !Tool("/usr/bin/codesign", "--verify", "--deep", "--strict", app)) return false;

            // What is inside has to be newer too, or a wrong tag would have her updating for ever.
            if (!Version.TryParse(Ask("/usr/bin/plutil", "-extract", "CFBundleShortVersionString", "raw", "-o", "-", Path.Combine(app, "Contents", "Info.plist")).Trim(), out var inside) || inside <= current) return false;

            // A running app may be renamed. Everything is on the same disk, so each step happens at once or not at all.
            Clear(Old);
            Directory.Move(App, Old);
            try { Directory.Move(app, App); }
            catch { Directory.Move(Old, App); throw; }
            return true;
        }

        /// <summary>Starts the app that is there now, once this one has gone.</summary>
        public static void StartAgain()
        {
            var p = new ProcessStartInfo("/bin/sh");
            foreach (string a in new[] { "-c", "while kill -0 \"$1\" 2>/dev/null; do sleep 0.2; done; exec /usr/bin/open \"$2\"", "sh", Environment.ProcessId.ToString(), App }) p.ArgumentList.Add(a);
            using (Process.Start(p)) { }
        }

        /// <returns>True on the first start after an update.</returns>
        public static bool CleanUp()
        {
            if (App == null) return false;
            bool updated = Directory.Exists(Old);
            Clear(Workshop);
            Clear(Old);
            return updated;
        }

        static void Clear(string folder)
        {
            try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        static bool Tool(string file, params string[] args) { return Start(file, args, out _) == 0; }
        static string Ask(string file, params string[] args) { return Start(file, args, out string said) == 0 ? said : ""; }

        static int Start(string file, string[] args, out string said)
        {
            var info = new ProcessStartInfo(file) { RedirectStandardOutput = true };
            foreach (string a in args) info.ArgumentList.Add(a);
            using (var p = Process.Start(info))
            {
                said = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                return p.ExitCode;
            }
        }
    }
}
