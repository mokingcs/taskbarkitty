using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace TaskbarKitty
{
    /// <summary>
    /// One person's records on the server, in one file with "revision key=value" for every change.
    /// Each change gets the next revision, so a PC only has to ask for what came after the last one it saw.
    /// </summary>
    public sealed class Store
    {
        /// <summary>Many years of studying. It keeps a broken PC from filling the disk.</summary>
        public const int Most = 200_000;

        readonly string file;
        readonly Dictionary<string, (string Value, long Revision)> all = new();
        // New at every start. The file may be an older one from a backup, with revisions the PCs have seen for something else,
        // so after a start they each go through everything once.
        readonly string id = Journal.NewId();
        long revision;

        public Store(string file)
        {
            this.file = file;
            if (File.Exists(file))
                foreach (string line in File.ReadLines(file))
                {
                    int space = line.IndexOf(' '), eq = line.IndexOf('=');
                    if (space < 1 || eq < space || !Records.Number(line[..space], out long at)) continue;       // half a line, from when the power went out
                    string key = line[(space + 1)..eq], value = line[(eq + 1)..];
                    if (!Records.Valid(key, value)) continue;
                    all[key] = (Records.Merge(key, all.TryGetValue(key, out var old) ? old.Value : null, value), at);
                    revision = Math.Max(revision, at);
                }
            // Always starts from a tidy file, so half a line at the end never gets something added to it.
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllLines(file + ".new", all.OrderBy(p => p.Value.Revision).Select(p => Line(p.Key)));
            File.Move(file + ".new", file, true);
        }

        /// <summary>Every session, the first one first, as it was put right afterwards.</summary>
        List<(DateTime Day, int Minutes, string Subject)> Sessions()
        {
            var found = new List<(long At, DateTime Day, int Minutes, string Subject)>();
            lock (all)
                foreach (var p in all)
                {
                    if (p.Key[0] != 's') continue;
                    var v = p.Value.Value.Split(',');
                    if (!Records.Number(v[0], out long at) || !Records.Day(v[2], out var day) || !Records.Number(v[1], out long minutes)) continue;
                    var words = v[4].Split('/');
                    string subject = words.Length > 1 ? words[1] : "";
                    if (all.TryGetValue("e/" + p.Key[2..], out var e))
                    {
                        var c = e.Value.Split(',');
                        if (c[2] == "1" || !Records.Number(c[1], out minutes)) continue;
                        subject = c[3];
                    }
                    found.Add((at, day, (int)minutes, Uri.UnescapeDataString(subject)));
                }
            return found.OrderBy(s => s.At).Select(s => (s.Day, s.Minutes, s.Subject)).ToList();
        }

        /// <summary>How much this person studied on a day, and in the week around it.</summary>
        public (int Day, int Week) Minutes(DateTime today)
        {
            var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
            var week = Sessions().Where(s => s.Day >= monday && s.Day < monday.AddDays(7)).ToList();
            return (Math.Min(week.Where(s => s.Day == today).Sum(s => s.Minutes), 24 * 60), Math.Min(week.Sum(s => s.Minutes), 7 * 24 * 60));
        }

        string Line(string key) => all[key].Revision.ToString(CultureInfo.InvariantCulture) + " " + key + "=" + all[key].Value;

        /// <summary>This person doesn't want friends to see it.</summary>
        public bool Hidden { get { lock (all) return all.TryGetValue("p/show", out var v) && v.Value.EndsWith(",0"); } }

        /// <summary>The value of a record, or null.</summary>
        public string Get(string key) { lock (all) return all.TryGetValue(key, out var v) ? v.Value : null; }

        /// <summary>What was studied, the last first, with the minutes on a day. The place is when it was first studied, so that a subject keeps its colour.</summary>
        public List<(string Name, int Day, int Place)> Subjects(DateTime today)
        {
            var sessions = Sessions().Where(s => s.Subject != "").ToList();
            var places = sessions.Select(s => s.Subject).Distinct().ToList();
            return sessions.AsEnumerable().Reverse().Select(s => s.Subject).Distinct().Take(12)
                .Select(n => (n, sessions.Where(s => s.Subject == n && s.Day == today).Sum(s => s.Minutes), places.IndexOf(n))).ToList();
        }

        /// <summary>Takes a letter from a PC and writes the answer. Throws a FormatException when it makes no sense.</summary>
        public byte[] Answer(byte[] letter)
        {
            var records = Letter.Read(letter, out string store, out long since);
            if (records.Any(r => !Records.Valid(r.Key, r.Value))) throw new FormatException("not a record");
            lock (all)
            {
                if (store != id) since = 0;             // it last spoke to another server, or to this one before a restart: tell it everything
                Put(records);
                // An older cat takes the level for a record it doesn't know, and leaves it alone.
                return Letter.Write(id, revision, all.Where(p => p.Value.Revision > since).Select(p => KeyValuePair.Create(p.Key, p.Value.Value)).Append(KeyValuePair.Create("level", Records.Level)));
            }
        }

        /// <summary>Puts these with the rest. They must be valid.</summary>
        public void Put(IEnumerable<KeyValuePair<string, string>> records)
        {
            lock (all)
            {
                var changed = new Dictionary<string, (string, long)>();
                foreach (var r in records)
                {
                    string old = changed.TryGetValue(r.Key, out var c) ? c.Item1 : all.TryGetValue(r.Key, out var a) ? a.Value : null;
                    string now = Records.Merge(r.Key, old, r.Value);
                    if (now != old) changed[r.Key] = (now, revision + 1);
                }
                if (changed.Count > 0)
                {
                    if (all.Count + changed.Count > Most) throw new FormatException("too many records");
                    // On disk before it is in memory, or in the answer.
                    File.AppendAllLines(file, changed.Select(p => (revision + 1).ToString(CultureInfo.InvariantCulture) + " " + p.Key + "=" + p.Value.Item1));
                    revision++;
                    foreach (var p in changed) all[p.Key] = p.Value;
                }
            }
        }
    }
}
