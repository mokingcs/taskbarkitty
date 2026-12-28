using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TaskbarKitty
{
    /// <summary>What you do with her that she remembers.</summary>
    public enum Deed { Petted, Ate, Played }

    /// <summary>Counts what happens in a day, and how close the two of you have become. She never likes you less for being away.</summary>
    public sealed class Diary
    {
        /// <summary>Points needed for each step. At most a day's worth is counted, so the last one takes three weeks.</summary>
        static readonly int[] Steps = { 0, 15, 60, 150, 300 };
        static readonly string[] Bonds = { "Still getting to know you", "Getting used to you", "Friends with you", "Good friends with you", "Best friends with you" };
        const int MostADay = 15, MostPets = 5;

        public const int BowAt = 2, CrownAt = 4;

        readonly Func<string, string> get;
        readonly Action<string, string> set;
        DateTime day;
        int pets, treats, games, earned, points;
        double asleep, unsaved;

        public Diary(Func<string, string> get, Action<string, string> set)
        {
            this.get = get; this.set = set;
            int.TryParse(get("Friendship"), out points);
            points = Math.Max(0, points);
            var d = get("Today").Split(',');
            if (d.Length != 6 || !DateTime.TryParseExact(d[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day)) return;
            int.TryParse(d[1], out pets); int.TryParse(d[2], out treats); int.TryParse(d[3], out games); int.TryParse(d[5], out earned);
            if (int.TryParse(d[4], out int s)) asleep = s;
        }

        /// <summary>0 for a new cat, up to 4 for best friends.</summary>
        public int Bond { get { return Steps.Count(s => points >= s) - 1; } }

        /// <returns>What she has to say when this made you closer friends, or null.</returns>
        public string Note(Deed what, DateTime today)
        {
            Turn(today);
            int before = Bond, worth = what == Deed.Ate ? 2 : 1;
            if (what == Deed.Petted) { if (++pets > MostPets) worth = 0; }
            else if (what == Deed.Ate) treats++;
            else games++;
            worth = Math.Min(worth, MostADay - earned);
            if (worth > 0) { earned += worth; points += worth; }
            Save();
            if (Bond == before) return null;
            return Bonds[Bond] + "!" + (Bond == BowAt ? " She has a new hat for you to try: a bow." : Bond == CrownAt ? " She has a new hat for you to try: a crown." : "");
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
            set("Friendship", points.ToString(CultureInfo.InvariantCulture));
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

        static string Count(int n, string what) { return n + " " + what + (n == 1 ? "" : "s"); }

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
