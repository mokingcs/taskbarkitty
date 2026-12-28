using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;

namespace TaskbarKitty
{
    /// <summary>The parts of the web view travel inside the exe, so that she is still one file with nothing to install.</summary>
    static class WebParts
    {
        /// <summary>Has to come before anything that mentions the web view.</summary>
        public static void Register()
        {
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                string name = new AssemblyName(e.Name).Name;
                if (name != "Microsoft.Web.WebView2.Core" && name != "Microsoft.Web.WebView2.WinForms") return null;
                return Assembly.Load(Read(name + ".dll"));
            };
        }

        static byte[] Read(string name)
        {
            using (var from = typeof(WebParts).Assembly.GetManifestResourceStream(name))
            using (var all = new MemoryStream()) { from.CopyTo(all); return all.ToArray(); }
        }

        /// <summary>One part is not .NET, and Windows only loads that from a file.</summary>
        /// <returns>The folder it is in.</returns>
        public static string Loader(string under)
        {
            string kind = RuntimeInformation.ProcessArchitecture.ToString(), folder = Path.Combine(under, "loader-" + kind), file = Path.Combine(folder, "WebView2Loader.dll");
            byte[] part = Read("WebView2Loader." + kind + ".dll");
            if (File.Exists(file) && File.ReadAllBytes(file).SequenceEqual(part)) return folder;
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(file, part);
            return folder;
        }
    }
}
