using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TaskbarKitty
{
    /// <summary>Names and values in a text file, a line for each.</summary>
    public sealed class SettingsFile
    {
        readonly string file;
        readonly Dictionary<string, string> all = new();
        bool behind;                // what is here isn't in the file yet

        /// <summary>There is a file, and it can't be read. It is left alone: writing would wipe everything that is in it.</summary>
        public bool Unreadable { get; }

        /// <param name="file">Null keeps everything in memory only.</param>
        public SettingsFile(string file)
        {
            this.file = file;
            if (file == null) return;
            try { foreach (var p in File.ReadAllLines(file).Select(l => l.Split('=', 2)).Where(p => p.Length == 2)) all[p[0]] = p[1]; }
            catch (Exception e) when (e is FileNotFoundException || e is DirectoryNotFoundException) { }        // the first time
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Unreadable = true; }
        }

        public string Get(string name) { return all.TryGetValue(name, out string v) ? v : ""; }

        public void Set(string name, string value)
        {
            all[name] = value.Replace("\n", " ").Replace("\r", " ");
            behind = true;
            Retry();
        }

        /// <summary>Writes what couldn't be written before. Call it now and then: mostly there is nothing.</summary>
        public void Retry()
        {
            if (!behind || file == null || Unreadable) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllLines(file + ".new", all.Select(p => p.Key + "=" + p.Value));
                File.Move(file + ".new", file, true);
                behind = false;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }     // she still does as asked, and tries again
        }
    }
}
