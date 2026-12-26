using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;

namespace TaskbarKitty
{
    /// <summary>What GitHub says about the newest release, and whether it is safe to take.</summary>
    public sealed class Release
    {
        const string Downloads = "https://github.com/mokingcs/taskbarkitty/releases/download/";

        public Version Version;
        public string Url, Sha256;

        /// <returns>Null unless it is newer than <paramref name="current"/>, from this project, and has a checksum.</returns>
        public static Release Newer(Stream json, Version current)
        {
            var r = (Json)new DataContractJsonSerializer(typeof(Json)).ReadObject(json);
            if (r.draft || r.prerelease || r.assets == null) return null;
            if (!Version.TryParse((r.tag_name ?? "").TrimStart('v'), out var version) || version <= current) return null;
            var exe = r.assets.FirstOrDefault(a => a.name == "TaskbarKitty.exe");
            if (exe == null || exe.browser_download_url == null || !exe.browser_download_url.StartsWith(Downloads, StringComparison.Ordinal)) return null;
            if (exe.digest == null || !exe.digest.StartsWith("sha256:", StringComparison.Ordinal)) return null;
            return new Release { Version = version, Url = exe.browser_download_url, Sha256 = exe.digest.Substring(7) };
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

#pragma warning disable 0649        // filled in by the serialiser
        [DataContract] sealed class Json
        {
            [DataMember] public string tag_name;
            [DataMember] public bool draft, prerelease;
            [DataMember] public Asset[] assets;
        }

        [DataContract] sealed class Asset
        {
            [DataMember] public string name, browser_download_url, digest;
        }
#pragma warning restore 0649
    }
}
