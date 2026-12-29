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
            string found = "failed";
            Release.State = "checking";
            try
            {
                Release release;
                using (var web = Client())
                using (var json = new MemoryStream(web.DownloadData(Latest)))
                    release = Release.Newer(json, current);
                if (release == null) { found = "latest"; return false; }
                found = "newer";

                byte[] file;
                using (var web = Client()) file = web.DownloadData(release.Url);
                if (!release.Matches(file)) return false;

                // Windows lets a running exe be renamed, though not overwritten.
                File.WriteAllBytes(exe + ".new", file);
                if (!Release.IsNewer(exe + ".new", current)) { found = "latest"; File.Delete(exe + ".new"); return false; }
                File.Delete(exe + ".old");
                File.Move(exe, exe + ".old");
                try { File.Move(exe + ".new", exe); }
                catch { File.Move(exe + ".old", exe); throw; }
                found = "ready";
                return true;
            }
            catch (Exception e) when (e is WebException || e is IOException || e is UnauthorizedAccessException
                                      || e is BadImageFormatException || e is System.Xml.XmlException || e is FormatException)
            {
                return false;               // offline, or somewhere she may not write: try again later
            }
            finally { Release.State = found; }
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

        /// <summary>Sends something to your own server, or throws an IOException that says what went wrong.</summary>
        public static byte[] Post(string url, string key, byte[] letter)
        {
            try
            {
                var web = WebRequest.CreateHttp(url);
                web.Method = "POST"; web.UserAgent = "TaskbarKitty"; web.ContentType = "text/plain";
                web.Timeout = web.ReadWriteTimeout = 30000;
                web.AllowAutoRedirect = false;          // the key is for this address and no other
                web.Headers[HttpRequestHeader.Authorization] = "Bearer " + key;
                using (var to = web.GetRequestStream()) to.Write(letter, 0, letter.Length);
                using (var answer = web.GetResponse())
                using (var from = answer.GetResponseStream())
                using (var all = new MemoryStream()) { from.CopyTo(all); return all.ToArray(); }
            }
            catch (WebException e)
            {
                var code = (e.Response as HttpWebResponse)?.StatusCode;
                throw new IOException(code == HttpStatusCode.Unauthorized ? "it doesn't know this link" : code == HttpStatusCode.NotFound ? Room.NothingThere : "no answer", e);
            }
        }

        static WebClient Client()
        {
            var web = new WebClient();
            web.Headers[HttpRequestHeader.UserAgent] = "TaskbarKitty";
            return web;
        }
    }
}
