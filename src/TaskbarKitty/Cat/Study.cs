using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TaskbarKitty
{
    /// <summary>What became of a goal. The numbers are kept in the journal, and a higher one wins.</summary>
    public enum Outcome { Unknown, NotYet, Partly, Done }

    /// <summary>Everything you studied, on all your PCs, and the fish that earned.</summary>
    public sealed class Study
    {
        /// <summary>Shorter than Shortest was no session. From Worth minutes on it earns a fish and counts for the week.</summary>
        public const int Shortest = 5, Worth = 15;

        public sealed class Session { public string Id, Goal; public DateTime Utc, Day; public int Minutes; public Outcome Outcome; }

        readonly Action<string, string> set;
        readonly Journal journal;
        List<Session> sessions;
        int read = -1, target;

        public Study(Func<string, string> get, Action<string, string> set, Journal journal)
        {
            this.set = set; this.journal = journal;
            if (int.TryParse(get("WeekTarget"), out int t) && t >= 2 && t <= 7) target = t;
        }

        /// <summary>On how many days a week you want to study, or 0.</summary>
        public int Target { get { return target; } set { target = value; set("WeekTarget", value.ToString(CultureInfo.InvariantCulture)); } }

        List<Session> All
        {
            get
            {
                if (read == journal.Version) return sessions;
                read = journal.Version;
                sessions = new List<Session>();
                foreach (var r in journal.Kind("s"))
                {
                    var v = r.Value.Split(',');
                    Records.Number(v[0], out long ticks); Records.Number(v[1], out long minutes); Records.Day(v[2], out var day); Records.Number(v[3], out long outcome);
                    sessions.Add(new Session { Id = r.Key, Utc = new DateTime(ticks, DateTimeKind.Utc), Minutes = (int)minutes, Day = day, Outcome = (Outcome)outcome, Goal = Uri.UnescapeDataString(v[4]) });
                }
                sessions.Sort((a, b) => a.Utc.CompareTo(b.Utc));
                return sessions;
            }
        }

        /// <summary>One for a session worth the name, and one more for every 25 minutes after the first 25.</summary>
        public static int FishFor(int minutes) { return minutes < Worth ? 0 : Math.Max(1, minutes / 25); }

        /// <summary>Fish she has earned and not eaten.</summary>
        public int Fish { get { return Math.Max(0, All.Sum(s => FishFor(s.Minutes)) - journal.Total("fed")); } }

        public void Feed() { if (Fish > 0) journal.Add("fed", 1); }

        /// <returns>The name of the session.</returns>
        public string Log(int minutes, string goal, DateTime utc, DateTime day)
        {
            string id = "s/" + Journal.NewId();
            journal.Set(id, string.Join(",", utc.Ticks.ToString(CultureInfo.InvariantCulture), minutes.ToString(CultureInfo.InvariantCulture), Records.Day(day), "0", Uri.EscapeDataString(goal)));
            return id;
        }

        public void Tell(string id, Outcome outcome)
        {
            var v = journal.Get(id)?.Split(',');
            if (v == null) return;
            v[3] = ((int)outcome).ToString(CultureInfo.InvariantCulture);
            journal.Set(id, string.Join(",", v));
        }

        static DateTime Monday(DateTime day) { return day.Date.AddDays(-(((int)day.DayOfWeek + 6) % 7)); }

        IEnumerable<Session> Week(DateTime today) { var from = Monday(today); return All.Where(s => s.Day >= from && s.Day < from.AddDays(7)); }

        /// <summary>The days of this week on which you did a real session.</summary>
        public int DaysThisWeek(DateTime today) { return Week(today).Where(s => s.Minutes >= Worth).Select(s => s.Day).Distinct().Count(); }

        public static string Long(int minutes)
        {
            return minutes < 60 ? Diary.Count(minutes, "minute") : minutes / 60 + " h" + (minutes % 60 == 0 ? "" : " " + minutes % 60 + " min");
        }

        /// <summary>What it says in the diary. Days without studying are never mentioned.</summary>
        public string[] Lines(DateTime today)
        {
            var lines = new List<string>();
            var now = All.Where(s => s.Day == today.Date).ToList();
            var week = Week(today).ToList();
            if (now.Count > 0) lines.Add("Studied today: " + Long(now.Sum(s => s.Minutes)) + " in " + Diary.Count(now.Count, "session"));
            int days = DaysThisWeek(today);
            if (week.Count > 0 || target > 0)
                lines.Add("This week: " + Long(week.Sum(s => s.Minutes)) + (target == 0 ? " on " + Diary.Count(Math.Max(1, days), "day") : ", " + days + " of " + target + " days" + (days >= target ? ", you did it!" : "")));
            var last = All.LastOrDefault(s => s.Goal != "");
            if (last != null) lines.Add("Last goal: " + Short(last.Goal) + (last.Outcome == Outcome.Done ? " (done)" : last.Outcome == Outcome.Partly ? " (partly done)" : ""));
            if (All.Count > 0) lines.Add("All together: " + Long(All.Sum(s => s.Minutes)));
            return lines.ToArray();
        }

        public static string Short(string text) { return text.Length > 40 ? text.Substring(0, 39) + "\u2026" : text; }
    }

    /// <summary>The little things she finds while you study.</summary>
    public sealed class Collection
    {
        /// <summary>In the order of the drawings, and of the numbers in the journal: only ever add to the end.</summary>
        public static readonly string[] Finds = { "a button", "a pebble", "a leaf", "an acorn", "a bottle cap", "a feather", "a seashell", "a marble", "an old key", "a coin", "a golden bell", "a fallen star" };
        const int Common = 6, Uncommon = 10;

        readonly Journal journal;
        readonly Random rng;

        public Collection(Journal journal, Random rng) { this.journal = journal; this.rng = rng; }

        public int[] Counts
        {
            get
            {
                var n = new int[Finds.Length];
                foreach (var r in journal.Kind("g")) if (Records.Number(r.Value.Split(',')[1], out long i) && i < n.Length) n[i]++;
                return n;
            }
        }

        /// <param name="special">For a week that went as planned: something that isn't there yet, the rarest first.</param>
        /// <returns>What she found.</returns>
        public int Find(DateTime day, bool special)
        {
            var have = Counts;
            int luck = rng.Next(100), what = luck < 65 ? rng.Next(Common) : luck < 93 ? rng.Next(Common, Uncommon) : rng.Next(Uncommon, Finds.Length);
            if (special) { int missing = Array.LastIndexOf(have, 0); what = missing >= 0 ? missing : rng.Next(Uncommon, Finds.Length); }
            journal.Set("g/" + Journal.NewId(), Records.Day(day) + "," + what.ToString(CultureInfo.InvariantCulture));
            return what;
        }

        /// <summary>One line for each thing, for in a menu. What she hasn't found stays a secret.</summary>
        public static string Line(int find, int count) { return count == 0 ? "???" : char.ToUpperInvariant(Finds[find][Finds[find].IndexOf(' ') + 1]) + Finds[find].Substring(Finds[find].IndexOf(' ') + 2) + (count > 1 ? " \u00d7 " + count : ""); }
    }
}
