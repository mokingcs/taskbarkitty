using System;
using System.IO;
using System.Net;

namespace TaskbarKitty
{
    /// <summary>Swaps the exe for the newest release on GitHub. The next start is the new one.</summary>
    static class Updater
    {
        const string Latest = "https://api.github.com/repos/mokingcs/taskbarkitty/releases/latest";

        /// <returns>True when a newer exe is now in place. False when there is none, or anything went wrong.</returns>
        public static bool Run(string exe, Version current)
        {
            try
            {
                Release release;
                using (var web = Client())
                using (var json = new MemoryStream(web.DownloadData(Latest)))
                    release = Release.Newer(json, current);
                if (release == null) return false;

                byte[] file;
                using (var web = Client()) file = web.DownloadData(release.Url);
                if (!release.Matches(file)) return false;

                // Windows lets a running exe be renamed, though not overwritten.
                File.WriteAllBytes(exe + ".new", file);
                if (!Release.IsNewer(exe + ".new", current)) { File.Delete(exe + ".new"); return false; }
                File.Delete(exe + ".old");
                File.Move(exe, exe + ".old");
                try { File.Move(exe + ".new", exe); }
                catch { File.Move(exe + ".old", exe); throw; }
                return true;
            }
            catch (Exception e) when (e is WebException || e is IOException || e is UnauthorizedAccessException
                                      || e is BadImageFormatException || e is System.Xml.XmlException || e is FormatException)
            {
                return false;               // offline, or somewhere she may not write: try again later
            }
        }

        public static void CleanUp(string exe)
        {
            try { File.Delete(exe + ".old"); File.Delete(exe + ".new"); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        /// <summary>Fetches an address, or throws an IOException.</summary>
        public static byte[] Fetch(string url)
        {
            try { using (var web = Client()) return web.DownloadData(url); }
            catch (WebException e) { throw new IOException(e.Message, e); }
        }

        static WebClient Client()
        {
            var web = new WebClient();
            web.Headers[HttpRequestHeader.UserAgent] = "TaskbarKitty";
            return web;
        }
    }
}
