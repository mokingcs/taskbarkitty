using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TaskbarKitty
{
    /// <summary>A stretch of work. Kept by the clock on the wall, so it survives a restart or an update.</summary>
    public sealed class FocusTimer
    {
        readonly Action<string, string> set;
        DateTime ends;
        int length;

        public FocusTimer(Func<string, string> get, Action<string, string> set)
        {
            this.set = set;
            var p = get("Focus").Split(',');
            if (p.Length == 2 && Moment.Read(p[0], out var at) && int.TryParse(p[1], out int minutes)) { ends = at; length = minutes; }
        }

        public bool Running { get { return length > 0; } }

        public void Start(int minutes, DateTime utc) { length = minutes; ends = utc.AddMinutes(minutes); set("Focus", Moment.Write(ends) + "," + minutes); }
        public void Stop() { length = 0; set("Focus", ""); }
        public int MinutesLeft(DateTime utc) { return Math.Max(1, (int)Math.Ceiling((ends - utc).TotalMinutes)); }

        /// <returns>What to say when the time is up, else null.</returns>
        public string Tick(DateTime utc)
        {
            if (!Running || utc < ends) return null;
            bool late = utc - ends > TimeSpan.FromMinutes(10);      // the PC was off: that was a break already
            string said = length + " minutes are up. Time for a break!";
            Stop();
            return late ? null : said;
        }
    }

    static class Moment
    {
        public static string Write(DateTime utc) { return utc.Ticks.ToString(CultureInfo.InvariantCulture); }

        public static bool Read(string s, out DateTime utc)
        {
            bool ok = long.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out long t) && t <= DateTime.MaxValue.Ticks;
            utc = ok ? new DateTime(t, DateTimeKind.Utc) : default(DateTime);
            return ok;
        }
    }

    /// <summary>Things she was asked to remember. Nothing is lost while the PC is off, only said later.</summary>
    public sealed class Reminders
    {
        public sealed class Item { public DateTime At; public string What; }

        readonly Action<string, string> set;
        readonly List<Item> all = new List<Item>();

        public Reminders(Func<string, string> get, Action<string, string> set)
        {
            this.set = set;
            foreach (string line in get("Reminders").Split(';'))
            {
                int colon = line.IndexOf(':');
                if (colon > 0 && Moment.Read(line.Substring(0, colon), out var at)) all.Add(new Item { At = at, What = Uri.UnescapeDataString(line.Substring(colon + 1)) });
            }
        }

        /// <summary>The ones still to come, soonest first.</summary>
        public IReadOnlyList<Item> Waiting { get { return all.OrderBy(i => i.At).ToList(); } }

        public void Add(string what, DateTime at) { all.Add(new Item { At = at, What = what.Trim() }); Save(); }
        public void Remove(Item item) { all.Remove(item); Save(); }

        /// <returns>What to say now, or null.</returns>
        public string Tick(DateTime utc)
        {
            if (all.Count == 0) return null;
            var due = all.Where(i => i.At <= utc).OrderBy(i => i.At).ToList();
            if (due.Count == 0) return null;
            foreach (var i in due) all.Remove(i);
            Save();
            return string.Join(Environment.NewLine, due.Select(i => (i.What == "" ? "You asked me to remind you." : i.What)
                + (utc - i.At > TimeSpan.FromMinutes(5) ? " (this was for " + When(i.At) + ")" : "")));
        }

        /// <summary>The time on the wall, with the day when that isn't today.</summary>
        public static string When(DateTime utc)
        {
            var at = utc.ToLocalTime();
            return at.ToString(at.Date == DateTime.Today ? "HH:mm" : "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        }

        void Save() { set("Reminders", string.Join(";", all.Select(i => Moment.Write(i.At) + ":" + Uri.EscapeDataString(i.What)))); }
    }

    /// <summary>The hours in which she makes no sound, or isn't there at all.</summary>
    public sealed class QuietTimes
    {
        public enum Kind { Off, NoSounds, Hide }

        readonly Action<string, string> set;
        Kind mode;
        int from = 22, until = 8;
        bool weekdays;
        DateTime skipped;               // she was called back: leave her be until then

        public QuietTimes(Func<string, string> get, Action<string, string> set)
        {
            this.set = set;
            var p = get("Quiet").Split(',');
            if (p.Length != 4 || !int.TryParse(p[0], out int m) || !int.TryParse(p[1], out int f) || !int.TryParse(p[2], out int u)) return;
            if (m < 0 || m > 2 || f < 0 || f > 23 || u < 0 || u > 23) return;
            mode = (Kind)m; from = f; until = u; weekdays = p[3] == "1";
        }

        public Kind Mode { get { return mode; } set { mode = value; Save(); } }
        public int From { get { return from; } set { from = value; Save(); } }
        public int Until { get { return until; } set { until = value; Save(); } }
        /// <summary>Only on nights and days that begin from Monday to Friday.</summary>
        public bool Weekdays { get { return weekdays; } set { weekdays = value; Save(); } }

        void Save() { skipped = default(DateTime); set("Quiet", (int)mode + "," + from + "," + until + "," + (weekdays ? 1 : 0)); }

        /// <param name="ends">When these quiet hours are over.</param>
        bool Now(DateTime now, out DateTime ends)
        {
            ends = default(DateTime);
            if (mode == Kind.Off || from == until) return false;
            var start = now.Date.AddHours(from);
            if (now < start) start = start.AddDays(-1);
            ends = start.Date.AddHours(until);
            if (until < from) ends = ends.AddDays(1);
            return now < ends && !(weekdays && (start.DayOfWeek == DayOfWeek.Saturday || start.DayOfWeek == DayOfWeek.Sunday));
        }

        public bool Silent(DateTime now) { return Now(now, out _); }
        public bool Hides(DateTime now) { return mode == Kind.Hide && now >= skipped && Now(now, out _); }

        /// <summary>Has her stay for the rest of these quiet hours.</summary>
        public void Skip(DateTime now) { if (Now(now, out var ends)) skipped = ends; }
    }

    /// <summary>How fast somebody is typing. It is only ever told how many keys, never which.</summary>
    public sealed class TypingPace
    {
        double rate;

        public bool Fast { get; private set; }

        public void Measure(int presses, double dt)
        {
            if (dt <= 0) return;
            rate += (presses / dt - rate) * Math.Min(1, dt / 1.5);
            if (rate > 3.5) Fast = true; else if (rate < 1) Fast = false;
        }
    }
}
