using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TaskbarKitty
{
    /// <summary>
    /// A stretch of work, against the clock or for as long as it goes well, and the break after it.
    /// Work is kept by the clock on the wall, so it survives a restart or an update.
    /// </summary>
    public sealed class FocusTimer
    {
        /// <summary>Minutes. Nobody works longer than this without a break; it was forgotten.</summary>
        public const int Longest = 180;
        static readonly TimeSpan Gap = TimeSpan.FromMinutes(10);       // longer than this without a tick, and the PC was off

        /// <summary>A stretch that is over.</summary>
        public sealed class Finished
        {
            public int Minutes; public string Id, Goal, Subject; public DateTime Started;
            /// <summary>It began on this PC, and not on another one of yours.</summary>
            public bool Mine;
            /// <summary>Another PC counts it for your friendship.</summary>
            public bool Elsewhere;
            /// <summary>The PC was off when it ended: that was a break already.</summary>
            public bool Late;
        }

        readonly Action<string, string> set;
        DateTime started, seen, rest;
        int length;                 // 0 counts up
        bool running, mine;
        Rounds plan;                // that this stretch is a part of, or null
        TimerState shared;          // the last stretch any of your PCs told of, also after it has ended

        public FocusTimer(Func<string, string> get, Action<string, string> set)
        {
            this.set = set;
            Load(get);
            string turn = get("Turn");
            shared = turn.Length > 2 ? TimerState.Read(turn.Substring(2)) : null;
            mine = !turn.StartsWith("0", StringComparison.Ordinal);
            // An older version, which knows nothing of turns, may have started or ended one meanwhile.
            if (running && (shared == null || shared.Ended || shared.Started != started)) { mine = true; shared = New(); }
            else if (!running && shared != null) shared.Ended = true;
            plan = Rounds.Read(get("Rounds"));
            if (plan != null && plan.Id != shared?.Id) plan = null;
            if (plan != null && !running && !plan.Over) rest = PlannedRest;
        }

        /// <summary>The rounds you are in, or null.</summary>
        public Rounds Plan { get { return plan; } }
        /// <summary>After this break the next round begins by itself.</summary>
        public bool More { get { return plan != null && plan.More; } }
        DateTime PlannedRest { get { return shared.Started.AddMinutes(shared.Length + (plan.More ? plan.Break : plan.Last)); } }

        /// <summary>The break that was planned after this stretch.</summary>
        /// <returns>False when there was no plan.</returns>
        public bool RestAsPlanned()
        {
            if (plan == null || plan.Over || running) return false;
            rest = PlannedRest;
            return true;
        }

        /// <param name="begin">When it begins, which is the same on all your PCs unless you skip the break.</param>
        public void NextRound(DateTime begin, DateTime utc)
        {
            rest = default(DateTime);
            running = true; started = begin; seen = utc; length = plan.Work; Goal = shared.Goal; Subject = shared.Subject;
            shared = New(); shared.Id = Rounds.Name(plan.Id);
            plan.Id = shared.Id; plan.Round++;
            Save();
        }

        public void StopRounds() { if (plan != null) plan.Over = true; rest = default(DateTime); Save(); }

        /// <summary>What another PC knows of the rounds.</summary>
        public void Hear(Rounds told, DateTime utc)
        {
            if (told == null || shared == null || told.Id != shared.Id) return;
            bool stopped = told.Over && plan != null && !plan.Over && !running;
            if (plan == null) plan = told; else if (told.Over) plan.Over = true;
            if (stopped) rest = default(DateTime);
            else if (!running && !plan.Over && rest == default(DateTime) && PlannedRest > utc) rest = PlannedRest;
            Save();
        }

        TimerState New() { return new TimerState { Turn = (shared?.Turn ?? 0) + 1, Id = Journal.NewId(), Started = started, Length = length, Seen = seen, Goal = Goal, Subject = Subject }; }

        /// <summary>For your other PCs. Null when there never was one.</summary>
        public TimerState Shared { get { return shared; } }

        /// <summary>Another PC stopped it, and keeps what came of it.</summary>
        public void Drop(TimerState now) { running = false; Goal = Subject = ""; shared = now; Save(); }

        /// <summary>Another PC started this one, or has stopped it already.</summary>
        public void Adopt(TimerState now, DateTime utc)
        {
            if (plan != null) { plan = null; rest = default(DateTime); }
            shared = now; mine = false; running = !now.Ended;
            if (running) { rest = default(DateTime); started = now.Started; length = now.Length; seen = now.Seen > utc ? utc : now.Seen; Goal = now.Goal; Subject = now.Subject; }
            Save();
        }

        /// <summary>Another PC was awake when this one wasn't.</summary>
        public void SeenAt(DateTime at, DateTime utc) { if (running && at > seen) { seen = at > utc ? utc : at; Save(); } }

        void Load(Func<string, string> get)
        {
            var p = get("Focus").Split(',');
            if (p.Length < 2 || !Moment.Read(p[0], out var at) || !int.TryParse(p[1], out int minutes) || minutes < 0 || minutes > Longest) return;
            // Up to version 1.3 it was the end that was kept.
            started = seen = p.Length == 2 ? at.AddMinutes(-minutes) : at;
            length = minutes; running = true;
            if (p.Length < 4) return;
            if (Moment.Read(p[2], out var last)) seen = last;
            Goal = Uri.UnescapeDataString(p[3]);
            if (p.Length > 4) Subject = Uri.UnescapeDataString(p[4]);
        }

        public bool Running { get { return running; } }
        /// <summary>It goes on until you stop it.</summary>
        public bool Open { get { return running && length == 0; } }
        public bool OnBreak { get { return rest != default(DateTime); } }
        /// <summary>What you are working on, or empty.</summary>
        public string Goal { get; private set; } = "";
        public string Subject { get; private set; } = "";
        /// <summary>When this stretch began, and how long it should take, or 0.</summary>
        public DateTime Started { get { return started; } }
        public int Length { get { return length; } }
        /// <summary>When the break is over.</summary>
        public DateTime RestEnds { get { return rest; } }

        /// <param name="minutes">0 counts up until you stop.</param>
        /// <param name="begin">When it isn't now.</param>
        public void Start(int minutes, DateTime utc, string goal = "", string subject = "", Rounds rounds = null, DateTime? begin = null)
        {
            rest = default(DateTime);
            running = true; length = minutes; started = begin ?? utc; seen = utc; Goal = goal; Subject = subject; mine = true;
            shared = New();
            plan = rounds; if (plan != null) plan.Id = shared.Id;
            Save();
        }

        public void Rest(int minutes, DateTime utc) { rest = utc.AddMinutes(minutes); }
        public void EndRest() { rest = default(DateTime); if (plan != null && !plan.More) { plan.Over = true; Save(); } }

        void Save()
        {
            if (running && shared != null) shared.Seen = seen;
            if (shared != null) set("Turn", (mine ? "1," : "0,") + shared);
            set("Rounds", plan == null ? "" : plan.ToString());
            Keep();
        }

        void Keep() { set("Focus", running ? Moment.Write(started) + "," + length + "," + Moment.Write(seen) + "," + Uri.EscapeDataString(Goal) + "," + Uri.EscapeDataString(Subject) : ""); }

        static int Minutes(TimeSpan t) { return Math.Max(0, Math.Min(Longest, (int)Math.Floor(t.TotalMinutes + 1e-6))); }

        public int MinutesLeft(DateTime utc) { return Math.Max(1, (int)Math.Ceiling(((OnBreak ? rest : started.AddMinutes(length)) - utc).TotalMinutes)); }
        public int MinutesDone(DateTime utc) { return Minutes(utc - started); }

        /// <summary>You stop it yourself.</summary>
        public Finished Stop(DateTime utc)
        {
            if (!running) return null;
            int most = length == 0 ? Longest : length;
            if (plan != null && utc < started.AddMinutes(length)) plan.Over = true;
            return End(Math.Min(most, MinutesDone(utc)), false);
        }

        Finished End(int minutes, bool late)
        {
            var f = new Finished { Minutes = minutes, Goal = Goal, Subject = Subject, Started = started, Late = late, Id = shared.Id, Mine = mine };
            if (late) plan = null;
            shared.Ended = true; shared.Seen = started.AddMinutes(minutes);
            running = false; Goal = Subject = "";
            Save();
            return f;
        }

        /// <summary>This PC, or the app, was off for a while during this stretch.</summary>
        public bool Missed(DateTime utc) { return running && utc - seen > Gap; }

        /// <returns>What has just ended, else null.</returns>
        public Finished Tick(DateTime utc)
        {
            if (!running) return null;
            var last = seen;
            bool off = utc - last > Gap;
            var ends = started.AddMinutes(length == 0 ? Longest : length);
            // Only the time she was there for counts, or a forgotten one would go on all night.
            if (utc >= ends) return utc - ends > Gap && off ? End(Minutes(last - started), true) : End(length == 0 ? Longest : length, false);
            if (length == 0 && off) return End(Minutes(last - started), true);
            if (utc - last >= TimeSpan.FromMinutes(1) || utc < last) { seen = utc; Save(); }
            return null;
        }

        /// <returns>True once, when the break is over.</returns>
        public bool TickRest(DateTime utc)
        {
            if (!OnBreak || utc < rest) return false;
            if (More && utc - rest <= Gap) return true;               // the next round is up to the caller
            if (More) { StopRounds(); return false; }                   // the PC was off
            EndRest();
            return true;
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
