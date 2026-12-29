using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;

namespace TaskbarKitty
{
    /// <summary>What GitHub says about the newest release, and whether it is safe to take.</summary>
    public sealed class Release
    {
        const string Downloads = "https://github.com/mokingcs/taskbarkitty/releases/download/";

        /// <summary>What the last look at GitHub came to, for her window: "checking", "latest", "ready" once it is in place, "newer" when she can't take it, "failed", or nothing yet.</summary>
        public static volatile string State = "";

        public Version Version;
        public string Url, Sha256;

        /// <param name="file">The download for this system.</param>
        /// <returns>Null unless it is newer than <paramref name="current"/>, from this project, and has a checksum.</returns>
        public static Release Newer(Stream json, Version current, string file = "TaskbarKitty.exe")
        {
            // Read as XML, which works the same on Windows and in the Mac app.
            using (var reader = JsonReaderWriterFactory.CreateJsonReader(json, XmlDictionaryReaderQuotas.Max))
            {
                if (!reader.IsStartElement()) return null;          // an empty answer
                var r = XElement.Load(reader);
                if ((string)r.Element("draft") != "false" || (string)r.Element("prerelease") != "false") return null;
                if (!Version.TryParse(((string)r.Element("tag_name") ?? "").TrimStart('v'), out var version) || version <= current) return null;
                var found = r.Elements("assets").Elements("item").FirstOrDefault(a => (string)a.Element("name") == file);
                string url = (string)found?.Element("browser_download_url"), digest = (string)found?.Element("digest");
                if (url == null || !url.StartsWith(Downloads, StringComparison.Ordinal)) return null;
                if (digest == null || !digest.StartsWith("sha256:", StringComparison.Ordinal)) return null;
                return new Release { Version = version, Url = url, Sha256 = digest.Substring(7) };
            }
        }

        public bool Matches(byte[] file)
        {
            using (var sha = SHA256.Create())
                return string.Equals(BitConverter.ToString(sha.ComputeHash(file)).Replace("-", ""), Sha256, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Whether the exe really is newer. The tag alone can't say: one that runs ahead of the exe inside
        /// would have every cat downloading it and restarting for ever.
        /// </summary>
        public static bool IsNewer(string exe, Version current)
        {
            return System.Reflection.AssemblyName.GetAssemblyName(exe).Version > current;
        }
    }
}
