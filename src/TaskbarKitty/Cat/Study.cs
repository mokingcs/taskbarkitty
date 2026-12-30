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
        public const int Shortest = 1, Worth = 15;
        /// <summary>A night of studying belongs to the evening it began on: a new day starts at this hour.</summary>
        public const int NewDay = 5;
        const int LongestSubject = 30;

        public sealed class Session { public string Id, Goal, Subject; public DateTime Utc, Day; public int Minutes; public Outcome Outcome; }

        readonly Action<string, string> set;
        readonly Journal journal;
        List<Session> sessions;
        int read = -1, target, earned, worked;
        readonly List<string> subjects = new List<string>(), gone = new List<string>();     // in your order, and the ones you took off the list

        public Study(Func<string, string> get, Action<string, string> set, Journal journal)
        {
            this.set = set; this.journal = journal;
            if (int.TryParse(get("WeekTarget"), out int t) && t >= 2 && t <= 7) target = t;
            subjects.AddRange(Names(get("Subjects"))); gone.AddRange(Names(get("SubjectsGone")));
        }

        /// <summary>On how many days a week you want to study, or 0.</summary>
        public int Target { get { return target; } set { target = value; set("WeekTarget", value.ToString(CultureInfo.InvariantCulture)); } }

        /// <summary>Which day of studying a moment belongs to.</summary>
        public static DateTime DayOf(DateTime local) { return local.AddHours(-NewDay).Date; }

        static IEnumerable<string> Names(string kept) { return kept.Split(',').Where(n => n != "").Select(Uri.UnescapeDataString); }

        /// <summary>What you study: your own list, and whatever your other PCs have sessions, plans or exams of.</summary>
        public List<string> Subjects { get { return subjects.Concat(All.Select(s => s.Subject).Concat(Todos.Select(t => t.Subject)).Concat(Exams.Keys).Where(n => n != "" && !gone.Contains(n))).Distinct().ToList(); } }

        /// <returns>The name as it is kept, or null when there was none.</returns>
        public string AddSubject(string name)
        {
            name = Clip(name.Trim(), LongestSubject);
            if (name == "") return null;
            var all = Subjects;
            string same = all.FirstOrDefault(n => string.Equals(n, name, StringComparison.CurrentCultureIgnoreCase));
            if (same != null) return same;
            gone.Remove(name); subjects.Clear(); subjects.AddRange(all); subjects.Add(name);
            Keep();
            return name;
        }

        /// <summary>Takes it off the list. What you did for it stays.</summary>
        public void RemoveSubject(string name)
        {
            subjects.Remove(name);
            if (!gone.Contains(name)) gone.Add(name);
            Keep();
        }

        void Keep()
        {
            set("Subjects", string.Join(",", subjects.Select(Uri.EscapeDataString)));
            set("SubjectsGone", string.Join(",", gone.Select(Uri.EscapeDataString)));
        }

        /// <summary>Cuts a text, though never through the middle of an emoji.</summary>
        public static string Clip(string text, int longest)
        {
            if (text.Length <= longest) return text;
            return text.Substring(0, char.IsHighSurrogate(text[longest - 1]) ? longest - 1 : longest);
        }

        /// <summary>All sessions, oldest first.</summary>
        public IReadOnlyList<Session> Sessions { get { return All; } }

        List<Session> All
        {
            get
            {
                if (read == journal.Version) return sessions;
                read = journal.Version;
                sessions = new List<Session>(); earned = worked = 0;
                foreach (var r in journal.Kind("s"))
                {
                    var v = r.Value.Split(',');
                    Records.Number(v[0], out long ticks); Records.Number(v[1], out long minutes); Records.Day(v[2], out var day); Records.Number(v[3], out long outcome);
                    var words = v[4].Split('/');
                    // Whatever you change, she keeps what she earned with it.
                    earned += FishFor((int)minutes) + (Extra((int)minutes, (Outcome)outcome, words[0]) ? 1 : 0); worked += (int)minutes;
                    string subject = words.Length > 1 ? words[1] : "";
                    var change = journal.Get("e/" + r.Key.Substring(2))?.Split(',');
                    if (change != null)
                    {
                        if (change[2] == "1") continue;
                        Records.Number(change[1], out minutes); subject = change[3];
                    }
                    sessions.Add(new Session { Id = r.Key, Utc = new DateTime(ticks, DateTimeKind.Utc), Minutes = (int)minutes, Day = day, Outcome = (Outcome)outcome, Goal = Uri.UnescapeDataString(words[0]), Subject = Uri.UnescapeDataString(subject) });
                }
                sessions.Sort((a, b) => a.Utc.CompareTo(b.Utc));
                return sessions;
            }
        }

        /// <summary>One for a session worth the name, and one more for every 25 minutes after the first 25.</summary>
        public static int FishFor(int minutes) { return minutes < Worth ? 0 : Math.Max(1, minutes / 25); }

        /// <summary>One more for a real session in which you finished what you wanted to.</summary>
        static bool Extra(int minutes, Outcome outcome, string goal) { return minutes >= Worth && outcome == Outcome.Done && goal != ""; }
        /// <summary>Whether finishing the goal of this session brings a fish.</summary>
        public bool Pays(string id) { var v = journal.Get(id)?.Split(','); return v != null && Records.Number(v[1], out long minutes) && Extra((int)minutes, Outcome.Done, v[4].Split('/')[0]); }

        // ---- hours to be proud of: 10, 25, 50, 100, and then every 50 ----

        /// <summary>Fish for each of them, over all subjects together.</summary>
        public const int Proud = 3;
        static readonly int[] First = { 10, 25, 50, 100 };
        /// <summary>How many of them this is.</summary>
        public static int Milestones(int minutes) { int hours = minutes / 60; return hours < 100 ? First.Count(h => hours >= h) : 4 + (hours - 100) / 50; }
        /// <summary>The hours of the first, the second and so on, counted from 1.</summary>
        public static int Milestone(int number) { return number <= 4 ? First[number - 1] : 100 + (number - 4) * 50; }
        /// <summary>Minutes of all sessions, whatever you changed about them afterwards: she takes nothing back.</summary>
        public int Worked { get { return All == null ? 0 : worked; } }

        /// <summary>Fish she has earned, and not eaten or spent.</summary>
        public int Fish { get { return All == null ? 0 : Math.Max(0, earned + Milestones(worked) * Proud + Diary.Presents(journal.Total("points")) + journal.Total("swapfish") - journal.Total("fed") - journal.Total("spent")); } }

        public void Feed() { if (Fish > 0) journal.Add("fed", 1); }

        /// <param name="name">Two PCs that keep the same session give it the same name, so that it counts once.</param>
        /// <returns>The name of the session.</returns>
        public string Log(int minutes, string goal, DateTime utc, DateTime day, string subject = "", string name = null)
        {
            // The subject comes after the goal and a slash, which an escaped text never has. Servers and cats from before there were subjects take it too.
            string start = string.Join(",", utc.Ticks.ToString(CultureInfo.InvariantCulture), minutes.ToString(CultureInfo.InvariantCulture), Records.Day(day), "0,");
            string end = subject == "" ? "" : "/" + Uri.EscapeDataString(subject), words;
            // Escaped, a letter can take nine times the room, and a server refuses a record that is too long.
            while (start.Length + (words = Uri.EscapeDataString(goal)).Length + end.Length > Records.LongestValue) goal = Clip(goal, goal.Length - 1);
            string id = "s/" + (name ?? Journal.NewId());
            journal.Set(id, start + words + end);
            return id;
        }

        // ---- putting a session right ----

        /// <summary>It was shorter or longer, or for something else.</summary>
        public void Correct(string id, int minutes, string subject)
        {
            if (journal.Get(id) == null || !id.StartsWith("s/", StringComparison.Ordinal) || minutes < Shortest || minutes > FocusTimer.Longest) return;
            journal.Change("e/" + id.Substring(2), minutes.ToString(CultureInfo.InvariantCulture) + ",0," + Uri.EscapeDataString(Clip(subject, LongestSubject)));
        }

        /// <summary>Takes a session out of your time, or puts it back as it was.</summary>
        public void Remove(string id, bool gone)
        {
            var v = journal.Get(id)?.Split(',');
            if (v == null || !id.StartsWith("s/", StringComparison.Ordinal)) return;
            var words = v[4].Split('/');
            var was = journal.Get("e/" + id.Substring(2))?.Split(',') ?? new[] { "", v[1] == "0" ? "1" : v[1], "0", words.Length > 1 ? words[1] : "" };
            journal.Change("e/" + id.Substring(2), was[1] + (gone ? ",1," : ",0,") + was[3]);
        }

        // ---- what there is to do ----

        public sealed class Todo { public string Id, Subject, Text; }

        /// <summary>What isn't done yet, in the order you wrote it down.</summary>
        public List<Todo> Todos
        {
            get
            {
                return journal.Kind("t").Select(r => new { r.Key, V = r.Value.Split(',') }).Where(r => r.V[1] == "0").OrderBy(r => r.V[0].Length).ThenBy(r => r.V[0], StringComparer.Ordinal).ThenBy(r => r.Key, StringComparer.Ordinal)
                    .Select(r => new Todo { Id = r.Key, Subject = Uri.UnescapeDataString(r.V[2]), Text = Uri.UnescapeDataString(r.V[3]) }).ToList();
            }
        }

        public void AddTodo(string subject, string text)
        {
            text = Clip(text.Trim(), 80);
            string before = "0," + Uri.EscapeDataString(Clip(subject, LongestSubject)) + ",", words;
            if (text == "" || Todos.Count >= 200) return;
            while (before.Length + (words = Uri.EscapeDataString(text)).Length + 25 > Records.LongestValue) text = Clip(text, text.Length - 1);
            journal.Change("t/" + Journal.NewId(), before + words);
        }

        /// <param name="done">Else it only goes off the list.</param>
        public void EndTodo(string id, bool done)
        {
            var v = journal.Get(id)?.Split(',');
            if (v != null && id.StartsWith("t/", StringComparison.Ordinal)) journal.Change(id, (done ? "1," : "2,") + v[2] + "," + v[3]);
        }

        // ---- exams ----

        /// <summary>The days of the exams that are set, by subject.</summary>
        public Dictionary<string, DateTime> Exams
        {
            get
            {
                var all = new Dictionary<string, DateTime>();
                foreach (var r in journal.Kind("x")) { var v = r.Value.Split(','); if (Records.Day(v[1], out var day)) all[Uri.UnescapeDataString(v[2])] = day; }
                return all;
            }
        }

        /// <param name="day">Null when there is none after all.</param>
        public void SetExam(string subject, DateTime? day)
        {
            subject = Clip(subject, LongestSubject);
            if (subject != "") journal.Change("x/" + Rounds.Name(subject), (day == null ? "0" : Records.Day(day.Value)) + "," + Uri.EscapeDataString(subject));
        }

        public void Tell(string id, Outcome outcome)
        {
            var v = journal.Get(id)?.Split(',');
            if (v == null) return;
            v[3] = ((int)outcome).ToString(CultureInfo.InvariantCulture);
            journal.Set(id, string.Join(",", v));
        }

        /// <summary>Everything you studied, for a spreadsheet.</summary>
        /// <param name="between">Excel wants a semicolon where numbers are written with a comma.</param>
        public string Csv(char between)
        {
            string Cell(string text)
            {
                // A spreadsheet would run a text that begins like this as a formula.
                string bare = text.TrimStart();
                if (bare != "" && "=+-@".IndexOf(bare[0]) >= 0) text = "'" + text;
                return text.IndexOfAny(new[] { between, '"', '\n', '\r', ',', ';' }) < 0 ? text : "\"" + text.Replace("\"", "\"\"") + "\"";
            }
            var lines = new List<string> { string.Join(between.ToString(), "Date", "Start", "Minutes", "Subject", "Goal", "Finished", "Counts for") };
            foreach (var s in All)
            {
                var at = s.Utc.ToLocalTime();
                string how = s.Goal == "" ? "" : s.Outcome == Outcome.Done ? "Yes" : s.Outcome == Outcome.Partly ? "Partly" : s.Outcome == Outcome.NotYet ? "Not yet" : "";
                lines.Add(string.Join(between.ToString(), Records.Day(at), at.ToString("HH:mm", CultureInfo.InvariantCulture), s.Minutes.ToString(CultureInfo.InvariantCulture), Cell(s.Subject), Cell(s.Goal), how, Records.Day(s.Day)));
            }
            return string.Join("\r\n", lines) + "\r\n";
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
        public static readonly string[] Finds = { "a button", "a pebble", "a leaf", "an acorn", "a bottle cap", "a feather", "a seashell", "a marble", "an old key", "a coin", "a golden bell", "a fallen star",
            "a snowflake", "a pine cone", "a candy cane", "a tulip", "a painted egg", "a ladybird", "a strawberry", "a starfish", "a sunflower", "a chestnut", "a toadstool", "a little pumpkin" };
        /// <summary>The first ones are there all year. After those come a few for each <see cref="Season"/>, from winter on.</summary>
        public const int AllYear = 12, EachSeason = 3;
        /// <summary>So many spare ones for something else.</summary>
        public const int Price = 3;
        const int Common = 6, Uncommon = 10, Seasonal = 25;

        readonly Journal journal;
        readonly Random rng;

        public Collection(Journal journal, Random rng) { this.journal = journal; this.rng = rng; }

        public int[] Counts
        {
            get
            {
                var n = new int[Finds.Length];
                foreach (var r in journal.Kind("g")) if (Records.Number(r.Value.Split(',')[1], out long i) && i < n.Length) n[i]++;
                // Two PCs may have swapped the same one: the last one always stays.
                for (int i = 0; i < n.Length; i++) if (n[i] > 0) n[i] = Math.Max(1, n[i] - journal.Total("swap" + i));
                return n;
            }
        }

        /// <summary>How many there are more than one of each.</summary>
        public int Spares { get { return Counts.Sum(n => Math.Max(0, n - 1)); } }

        /// <summary>What can be found now and isn't there yet.</summary>
        public List<int> Missing(DateTime day)
        {
            var have = Counts; int first = AllYear + Season.Of(day) * EachSeason;
            return Enumerable.Range(0, AllYear).Concat(Enumerable.Range(first, EachSeason)).Where(i => have[i] == 0).ToList();
        }

        /// <summary>Gives away spare ones, of which there are most first, for something that isn't there yet. When nothing is missing it is for a golden fish.</summary>
        /// <returns>What it became, -1 for a fish, or null when there are too few.</returns>
        public int? Swap(DateTime day)
        {
            if (Spares < Price) return null;
            for (int i = 0; i < Price; i++) { var have = Counts; journal.Add("swap" + Array.IndexOf(have, have.Max()), 1); }
            var missing = Missing(day);
            if (missing.Count == 0) { journal.Add("swapfish", 1); return -1; }
            int what = missing[rng.Next(missing.Count)];
            journal.Set("g/" + Journal.NewId(), Records.Day(day) + "," + what.ToString(CultureInfo.InvariantCulture));
            return what;
        }

        /// <param name="special">For a week that went as planned: something that isn't there yet, the rarest first.</param>
        /// <returns>What she found.</returns>
        public int Find(DateTime day, bool special, string name = null)
        {
            var rng = name == null ? this.rng : new Random(Convert.ToInt32(name.Substring(0, 7), 16));       // the same on every PC
            int luck = rng.Next(100), what = luck < 65 ? rng.Next(Common) : luck < 93 ? rng.Next(Common, Uncommon) : rng.Next(Uncommon, AllYear);
            if (rng.Next(100) < Seasonal) what = AllYear + Season.Of(day) * EachSeason + rng.Next(EachSeason);
            if (special) { var missing = Missing(day); what = missing.Count == 0 ? rng.Next(Uncommon, AllYear) : missing.Any(i => i < AllYear) ? missing.Last(i => i < AllYear) : missing[0]; }
            journal.Set("g/" + (name ?? Journal.NewId()), Records.Day(day) + "," + what.ToString(CultureInfo.InvariantCulture));
            return what;
        }

        /// <summary>One line for each thing, for in a menu. What she hasn't found stays a secret.</summary>
        public static string Line(int find, int count) { return count == 0 ? "???" : char.ToUpperInvariant(Finds[find][Finds[find].IndexOf(' ') + 1]) + Finds[find].Substring(Finds[find].IndexOf(' ') + 2) + (count > 1 ? " \u00d7 " + count : ""); }
    }
}
