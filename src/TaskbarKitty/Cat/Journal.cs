using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace TaskbarKitty
{
    /// <summary>
    /// What is worth keeping for years: study sessions, finds and points, one small record each. Two journals can always be
    /// put together, in any order and as often as you like, because for every record there is one rule for which of two versions stays.
    ///   s/id           ticks,minutes,day,outcome,goal    a study session. The highest outcome stays.
    ///   g/id           day,find                          something she found
    ///   e/id           stamp,minutes,gone,subject        what you changed about session s/id. For this one and those below the highest stamp stays.
    ///   t/id           stamp,state,subject,text          something to do: 0 to do, 1 done, 2 taken off the list
    ///   x/id           stamp,day,subject                 an exam, or 0 for the day when there is none
    ///   p/show         stamp,0 or 1                      whether friends see you study
    ///   c/device/name  number                            a count that only ever goes up, one for each PC. The highest stays.
    /// </summary>
    public static class Records
    {
        public const int LongestKey = 60, LongestValue = 1000;
        /// <summary>Which kinds of records there are. A server that knows of the newer ones says so in its answers; others would refuse the whole letter.</summary>
        public const string Level = "2";
        public static bool Newer(string key) { return key[0] == 'e' || key[0] == 't' || key[0] == 'x' || key[0] == 'p'; }

        /// <summary>Whether this is a record at all. The server takes nothing else.</summary>
        public static bool Valid(string key, string value)
        {
            if (key.Length > LongestKey || value.Length > LongestValue || !key.All(ch => ch < 128 && (char.IsLetterOrDigit(ch) || ch == '/'))) return false;
            if (value.Any(ch => ch < ' ' || ch > '~')) return false;
            var k = key.Split('/'); var v = value.Split(',');
            if (k.Any(p => p == "")) return false;
            switch (k[0])
            {
                case "c": return k.Length == 3 && Number(value, out _);
                case "g": return k.Length == 2 && v.Length == 2 && Day(v[0], out _) && Number(v[1], out _);
                case "s": return k.Length == 2 && v.Length == 5 && Number(v[0], out long t) && t <= DateTime.MaxValue.Ticks && Number(v[1], out long m) && m <= FocusTimer.Longest
                                 && Day(v[2], out _) && Number(v[3], out long o) && o <= (int)Outcome.Done;
                case "e": return k.Length == 2 && v.Length == 4 && Number(v[0], out _) && Number(v[1], out long em) && em >= 1 && em <= FocusTimer.Longest && (v[2] == "0" || v[2] == "1");
                case "t": return k.Length == 2 && v.Length == 4 && Number(v[0], out _) && (v[1] == "0" || v[1] == "1" || v[1] == "2") && v[3] != "";
                case "x": return k.Length == 2 && v.Length == 3 && Number(v[0], out _) && (v[1] == "0" || Day(v[1], out _)) && v[2] != "";
                case "p": return key == "p/show" && v.Length == 2 && Number(v[0], out _) && (v[1] == "0" || v[1] == "1");
                default: return false;
            }
        }

        /// <summary>The version that stays. The same whichever comes first. Both must be valid.</summary>
        public static string Merge(string key, string a, string b)
        {
            if (a == null || a == b) return b;
            if (b == null) return a;
            long x = Rank(key, a), y = Rank(key, b);
            return x != y ? (x > y ? a : b) : string.CompareOrdinal(a, b) > 0 ? a : b;
        }

        static long Rank(string key, string value)
        {
            Number(key[0] == 'c' ? value : key[0] == 's' ? value.Split(',')[3] : Newer(key) ? value.Split(',')[0] : "0", out long n);
            return n;
        }

        public static bool Number(string s, out long n) { return long.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out n); }
        public static bool Day(string s, out DateTime day) { return DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day); }
        public static string Day(DateTime day) { return day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
    }

    /// <summary>
    /// The records of one person, in a text file of its own. A line is added for every change, and the file is tidied when it is opened.
    /// "*key=value" still has to go to the server, "key=value" doesn't, and "@store,revision,level" is how far the server's side has been read.
    /// </summary>
    public sealed class Journal
    {
        readonly Dictionary<string, string> all = new Dictionary<string, string>();
        readonly HashSet<string> unsent = new HashSet<string>();
        readonly string device;
        readonly string file;
        bool known, behind;                 // the file has been read; and it lacks something that is here
        double failing = -1, again;         // seconds since it first went wrong, and until the next try
        bool told;

        /// <summary>Goes up with every change, for whoever keeps sums.</summary>
        public int Version { get; private set; }
        /// <summary>Which server's records these were last put together with, and up to where.</summary>
        public string Store { get; private set; } = "";
        public long Revision { get; private set; }

        /// <param name="file">Null keeps everything in memory only.</param>
        /// <param name="device">A name for this PC, letters and digits only.</param>
        public Journal(string file, string device)
        {
            this.device = device; this.file = file;
            if (file != null) Tidy();
        }

        /// <summary>
        /// Writes everything to a new file that takes the place of the old one, so half a line in there does no harm.
        /// It never writes over a file that couldn't be read: that comes first, however late, and is put together with what is here.
        /// </summary>
        void Tidy()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                if (!known)
                {
                    if (File.Exists(file)) foreach (string line in File.ReadAllLines(file)) Read(line);
                    known = true; Version++;
                }
                var tidy = all.Select(p => Line(p.Key)).ToList();
                if (Store != "") tidy.Add(Seen());
                File.WriteAllLines(file + ".new", tidy);
                if (File.Exists(file)) File.Replace(file + ".new", file, null); else File.Move(file + ".new", file);
                behind = false;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Failed(); }
        }

        void Failed() { behind = true; again = 10; if (failing < 0) failing = 0; }

        /// <summary>Tries again what couldn't be written. Call it all the time.</summary>
        /// <returns>Something to say, or null.</returns>
        public string Tick(double dt)
        {
            if (failing < 0) return null;
            failing += dt;
            if (behind && (again -= dt) <= 0) Tidy();
            if (!behind)
            {
                bool relief = told;
                failing = -1; told = false;
                return relief ? "Everything is saved again." : null;
            }
            if (told || failing < 30) return null;          // a virus scanner is done with it by then
            told = true;
            return "I can't save what you do right now. Is the disk full? I'll keep trying. If you quit before I say it worked, it is lost.";
        }

        void Read(string line)
        {
            if (line.StartsWith("@", StringComparison.Ordinal))
            {
                var p = line.Substring(1).Split(',');
                // Without a level it was an older version of her that read it, and left out what she didn't know: start from the beginning.
                if (p.Length == 3 && p[2] == Records.Level && Records.Number(p[1], out long r)) { Store = p[0]; Revision = r; }
                return;
            }
            bool mine = line.StartsWith("*", StringComparison.Ordinal);
            int eq = line.IndexOf('=');
            if (eq < 1) return;
            string key = line.Substring(mine ? 1 : 0, eq - (mine ? 1 : 0)), value = line.Substring(eq + 1);
            if (!Records.Valid(key, value)) return;                 // half a line, from when the power went out
            all.TryGetValue(key, out string old);
            all[key] = Records.Merge(key, old, value);
            if (mine) unsent.Add(key); else if (all[key] == value) unsent.Remove(key);
        }

        string Line(string key) { return (unsent.Contains(key) ? "*" : "") + key + "=" + all[key]; }
        string Seen() { return "@" + Store + "," + Revision + "," + Records.Level; }

        void Write(IEnumerable<string> lines)
        {
            if (file == null) return;
            if (behind) { Tidy(); return; }
            try { File.AppendAllLines(file, lines); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Failed(); }
        }

        /// <summary>A name no other record has.</summary>
        public static string NewId() { return Guid.NewGuid().ToString("N").Substring(0, 16); }

        public string Get(string key) { return all.TryGetValue(key, out string v) ? v : null; }

        /// <summary>The records of one kind: "s", "g" or "c".</summary>
        public IEnumerable<KeyValuePair<string, string>> Kind(string kind) { string start = kind + "/"; return all.Where(p => p.Key.StartsWith(start, StringComparison.Ordinal)); }

        public void Set(string key, string value)
        {
            if (!Records.Valid(key, value)) throw new ArgumentException("not a record: " + key + "=" + value);
            all.TryGetValue(key, out string old);
            string now = Records.Merge(key, old, value);
            if (now == old) return;
            all[key] = now; unsent.Add(key); Version++;
            Write(new[] { Line(key) });
        }

        /// <summary>For a kind of record of which the last change stays: a stamp that is later than that of the one it replaces.</summary>
        public void Change(string key, string rest)
        {
            Records.Number((Get(key) ?? "0").Split(',')[0], out long old);
            Set(key, Math.Max(DateTime.UtcNow.Ticks, old + 1).ToString(CultureInfo.InvariantCulture) + "," + rest);
        }

        /// <summary>A count on all PCs together.</summary>
        public int Total(string name)
        {
            long sum = 0;
            foreach (var p in Kind("c")) if (p.Key.EndsWith("/" + name, StringComparison.Ordinal) && Records.Number(p.Value, out long n)) sum += Math.Min(n, int.MaxValue);
            return (int)Math.Min(sum, int.MaxValue);
        }

        string Counter(string name) { return "c/" + device + "/" + name; }
        public bool Counts(string name) { return all.ContainsKey(Counter(name)); }

        public void Add(string name, int more)
        {
            Records.Number(Get(Counter(name)) ?? "0", out long now);
            Set(Counter(name), (now + more).ToString(CultureInfo.InvariantCulture));
        }

        // ---- the server's side ----

        public bool Unsent { get { return unsent.Count > 0; } }
        /// <param name="newer">The server knows the newer kinds of records.</param>
        public bool UnsentTo(bool newer) { return unsent.Any(k => newer || !Records.Newer(k)); }

        /// <summary>What the server hasn't got yet, a part at a time.</summary>
        public Dictionary<string, string> ToSend(int most, bool newer = true) { return unsent.Where(k => newer || !Records.Newer(k)).Take(most).ToDictionary(k => k, k => all[k]); }

        /// <summary>Puts the server's answer into the journal.</summary>
        /// <param name="sent">What it was sent.</param>
        /// <param name="news">What it had to tell.</param>
        public void Receive(string store, long revision, Dictionary<string, string> sent, IEnumerable<KeyValuePair<string, string>> news)
        {
            var changed = new HashSet<string>();
            // Another server, or this one after a restart, maybe from an older backup: it needs everything again, apart from what it just told.
            if (store != Store) foreach (string k in all.Keys) if (unsent.Add(k)) changed.Add(k);
            foreach (var p in sent) if (all[p.Key] == p.Value && unsent.Remove(p.Key)) changed.Add(p.Key);
            foreach (var p in news)
            {
                if (!Records.Valid(p.Key, p.Value)) continue;               // from a newer version of her
                all.TryGetValue(p.Key, out string old);
                string now = Records.Merge(p.Key, old, p.Value);
                if (now != old) { all[p.Key] = now; Version++; changed.Add(p.Key); }
                if (now == p.Value ? unsent.Remove(p.Key) : unsent.Add(p.Key)) changed.Add(p.Key);
            }
            var lines = changed.Select(Line).ToList();
            if (store != Store || revision != Revision) { Store = store; Revision = revision; lines.Add(Seen()); }
            if (lines.Count > 0) Write(lines);
        }
    }
}
