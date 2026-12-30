using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TaskbarKitty
{
    /// <summary>What you do with her that she remembers.</summary>
    public enum Deed { Petted, Ate, Played, Feasted, Studied }

    /// <summary>Counts what happens in a day, and how close the two of you have become. She never likes you less for being away.</summary>
    public sealed class Diary
    {
        /// <summary>Points needed for each step. At most a day's worth is counted, so best friends takes three weeks, and the last one a hundred days.</summary>
        static readonly int[] Steps = { 0, 15, 60, 150, 300, Again, 2 * Again };
        static readonly string[] Bonds = { "Still getting to know you", "Getting used to you", "Friends with you", "Good friends with you", "Best friends with you", "Inseparable from you", "Family" };
        /// <summary>Every time you reach this many points more, there is a present of golden fish. That never ends.</summary>
        const int Again = 750, Present = 10;
        public static int Presents(int points) { return points / Again * Present; }
        const int MostADay = 15, MostPets = 5;

        public bool Female;
        public const int BowAt = 2, CrownAt = 4;

        readonly Func<string, string> get;
        readonly Action<string, string> set;
        readonly Journal journal;
        DateTime day;
        int pets, treats, games, earned;
        double asleep, unsaved;

        public Diary(Func<string, string> get, Action<string, string> set, Journal journal)
        {
            this.get = get; this.set = set; this.journal = journal;
            // Up to version 1.3 the points were a setting.
            if (!journal.Counts("points") && int.TryParse(get("Friendship"), out int before) && before > 0) journal.Add("points", before);
            var d = get("Today").Split(',');
            if (d.Length != 6 || !DateTime.TryParseExact(d[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day)) return;
            int.TryParse(d[1], out pets); int.TryParse(d[2], out treats); int.TryParse(d[3], out games); int.TryParse(d[5], out earned);
            if (int.TryParse(d[4], out int s)) asleep = s;
        }

        /// <summary>0 for a new cat, 4 for best friends, up to 6.</summary>
        public int Bond { get { int points = journal.Total("points"); return Steps.Count(s => points >= s) - 1; } }

        public string BondName { get { return Bonds[Bond]; } }
        public int Points { get { return journal.Total("points"); } }
        /// <summary>The points where this step began, and where the next one does. After the last step it is the next present.</summary>
        public int[] Step { get { int b = Bond, p = Points; return b + 1 == Steps.Length ? new[] { p / Again * Again, (p / Again + 1) * Again } : new[] { Steps[b], Steps[b + 1] }; } }
        /// <summary>Today, on this PC.</summary>
        public int Pets { get { return pets; } }
        public int Treats { get { return treats; } }
        public int Games { get { return games; } }

        /// <returns>What she has to say when this made you closer friends, or null.</returns>
        public string Note(Deed what, DateTime today, int times = 1)
        {
            Turn(today);
            int before = Bond, had = Presents(Points), worth = what == Deed.Ate ? 2 : what == Deed.Feasted ? 4 : what == Deed.Studied ? 3 * times : 1;
            if (what == Deed.Petted) { if (++pets > MostPets) worth = 0; }
            else if (what == Deed.Ate || what == Deed.Feasted) treats++;
            else if (what == Deed.Played) games++;
            // All of them ever, for the page about the two of you. The golden fish are counted already.
            if (what == Deed.Petted || what == Deed.Played || what == Deed.Ate) journal.Add(what == Deed.Petted ? "pets" : what == Deed.Played ? "games" : "treats", 1);
            worth = Math.Min(worth, MostADay - earned);
            if (worth > 0) { earned += worth; journal.Add("points", worth); }
            Save();
            string present = Presents(Points) == had ? "" : " There is a present for you: " + Present + " golden fish.";
            if (Bond == before) return present == "" ? null : present.Substring(1);
            return Bonds[Bond] + "!" + present + (Bond == BowAt ? (Female ? " She" : " He") + " has a new hat for you to try: a bow." : Bond == CrownAt ? (Female ? " She" : " He") + " has a new hat for you to try: a crown." : "");
        }

        /// <param name="sleeping">She is asleep where you could see her.</param>
        public void Tick(double dt, DateTime today, bool sleeping)
        {
            Turn(today);
            if (!sleeping) return;
            asleep += dt; unsaved += dt;
            if (unsaved >= 60) Save();
        }

        void Turn(DateTime today)
        {
            if (day == today.Date) return;
            if (day != default(DateTime)) set("Yesterday", Stamp(day) + "," + Summary());
            day = today.Date;
            pets = treats = games = earned = 0; asleep = 0;
            Save();
        }

        void Save()
        {
            unsaved = 0;
            set("Today", string.Join(",", Stamp(day), pets, treats, games, (int)asleep, earned));
        }

        static string Stamp(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

        string Summary()
        {
            var parts = new List<string>();
            if (pets > 0) parts.Add(Count(pets, "pet"));
            if (treats > 0) parts.Add(Count(treats, "treat"));
            if (games > 0) parts.Add(Count(games, "game"));
            int minutes = (int)(asleep / 60);
            if (minutes >= 60) parts.Add(Count(minutes / 60, "hour") + " asleep"); else if (minutes > 0) parts.Add(Count(minutes, "minute") + " asleep");
            return parts.Count == 0 ? "a quiet day" : string.Join(", ", parts);
        }

        public static string Count(int n, string what) { return n + " " + what + (n == 1 ? "" : "s"); }

        /// <summary>What it says in the diary, a line at a time.</summary>
        public string[] Lines(DateTime today, DateTime born)
        {
            Turn(today);
            var lines = new List<string> { "Today: " + Summary() };
            string last = get("Yesterday");
            if (last.StartsWith(Stamp(day.AddDays(-1)) + ",", StringComparison.Ordinal)) lines.Add("Yesterday: " + last.Substring(11));
            lines.Add(Bonds[Bond]);
            int days = (int)(day - born.Date).TotalDays;
            lines.Add(days <= 0 ? "Moved in today" : "Moved in " + Count(days, "day") + " ago");
            return lines.ToArray();
        }
    }
}
