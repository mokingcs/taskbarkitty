using System;
using System.Collections.Generic;
using System.Linq;

namespace TaskbarKitty
{
    /// <summary>Everything she keeps in mind besides where to put her paws. The same on Windows and on the Mac.</summary>
    public sealed class Companion
    {
        public readonly Diary Diary;
        public readonly FocusTimer Focus;
        public readonly Reminders Reminders;
        public readonly QuietTimes Quiet;
        public readonly Weather Weather;
        public readonly Journal Journal;
        public readonly Study Study;
        public readonly Collection Collection;
        public readonly Sync Sync;
        public readonly TypingPace Typing = new TypingPace();
        readonly Action<string, string> set;
        readonly List<string> toSay = new List<string>();
        bool paws;
        string greeted;
        string asking, lastGoal = "";       // the session she wants to know about, and what to go on with
        int lastLength;
        bool again;                         // she wants to know whether you go on
        double askedFor, toyIn;
        const double Patience = 30 * 60, Playtime = 45;

        /// <param name="journal">The file to keep what you achieve in, or null.</param>
        /// <param name="post">Sends bytes to an address with a key, and gives the answer or throws an IOException.</param>
        public Companion(Func<string, string> get, Action<string, string> set, Func<string, byte[]> download, Func<string, string, byte[], byte[]> post, string journal)
        {
            this.set = set;
            string device = get("Device");
            if (device.Length != 8) set("Device", device = Journal.NewId().Substring(0, 8));
            Journal = new Journal(journal, device);
            Study = new Study(get, set, Journal);
            Collection = new Collection(Journal, new Random());
            Sync = new Sync(get, set, Journal, post);
            Diary = new Diary(get, set, Journal);
            Focus = new FocusTimer(get, set);
            Reminders = new Reminders(get, set);
            Quiet = new QuietTimes(get, set);
            Weather = new Weather(get, set, download);
            paws = get("Typing") != "0";
            greeted = get("Greeted");
        }

        /// <summary>She paws along with fast typing.</summary>
        public bool Paws { get { return paws; } set { paws = value; set("Typing", value ? "1" : "0"); } }

        /// <summary>Her hats in the order of the <see cref="Hat"/>s. The last ones only once she has earned them.</summary>
        public string[] Hats
        {
            get
            {
                var all = new[] { "By season", "No hat", "Winter", "Summer", "Autumn", "Witch", "Party", "Bow", "Crown" };
                return all.Take(Diary.Bond >= Diary.CrownAt ? 9 : Diary.Bond >= Diary.BowAt ? 8 : 7).ToArray();
            }
        }

        public void Did(Deed what) { Did(what, DateTime.Now); }

        void Did(Deed what, DateTime now, int times = 1)
        {
            if (what == Deed.Feasted) Study.Feed();
            string said = Diary.Note(what, now, times);
            if (said != null) toSay.Add(said);
        }

        // ---- studying ----

        /// <summary>Something for her to put down next to her: a find, or yarn to play with in the break. Set back to null by who does it.</summary>
        public (Toss What, int Find)? Present;

        /// <param name="minutes">0 goes on until you stop.</param>
        public void StartFocus(int minutes, string goal, DateTime utc)
        {
            StopFocus(utc);
            if (goal.Length > 80) goal = goal.Substring(0, 80);
            if (goal != "" && char.IsHighSurrogate(goal[goal.Length - 1])) goal = goal.Substring(0, goal.Length - 1);
            asking = null; again = false; Present = null;
            Focus.Start(minutes, utc, goal);
        }

        public void StopFocus(DateTime utc)
        {
            bool open = Focus.Open;
            var f = Focus.Stop(utc);
            if (f != null) Reward(f, open ? 0 : f.Minutes, utc.ToLocalTime());
        }

        void Reward(FocusTimer.Finished f, int length, DateTime now)
        {
            if (f.Minutes < Study.Shortest) return;
            var day = f.Started.ToLocalTime().Date;
            int before = Study.DaysThisWeek(day), fish = Study.FishFor(f.Minutes);
            string id = Study.Log(f.Minutes, f.Goal, f.Started, day);
            if (fish > 0) Did(Deed.Studied, now, fish);
            if (f.Goal != "") { asking = id; askedFor = 0; }
            lastGoal = f.Goal; lastLength = length;
            if (f.Late) return;                     // that was a break already

            var said = new List<string> { Study.Long(f.Minutes) + (fish > 0 ? " done. Time for a break!" : " done.") };
            if (fish > 0)
            {
                int days = Study.DaysThisWeek(day);
                bool reached = Study.Target > 0 && days > before && days == Study.Target;
                if (reached) said.Add("That makes " + days + " days this week, just as you planned!");
                int find = Collection.Find(day, reached);
                said.Add("I earned " + (fish == 1 ? "a golden fish" : fish + " golden fish") + " and found you " + Collection.Finds[find] + ".");
                Present = (Toss.Gift, find);
                Focus.Rest(f.Minutes >= 50 ? 10 : 5, now.ToUniversalTime());
                toyIn = Playtime;
            }
            if (asking != null) said.Add("Did you finish \"" + Study.Short(f.Goal) + "\"? Click me to tell.");
            toSay.Add(string.Join(" ", said));
        }

        /// <summary>What she is waiting to hear, or null. A click on her brings it up.</summary>
        public string Question
        {
            get
            {
                if (asking != null) return "Did you finish \"" + Study.Short(lastGoal) + "\"?";
                return again ? "Ready for another round?" : null;
            }
        }

        public string[] Answers { get { return asking != null ? new[] { "Yes!", "Partly", "Not yet" } : new[] { "Yes", "Not now" }; } }

        /// <param name="choice">Which of the <see cref="Answers"/>, or below 0 when the question was closed.</param>
        public void Answer(int choice, DateTime utc)
        {
            if (asking != null)
            {
                if (choice >= 0) Study.Tell(asking, choice == 0 ? Outcome.Done : choice == 1 ? Outcome.Partly : Outcome.NotYet);
                if (choice == 0) lastGoal = "";         // the next round is for something else
                asking = null;
            }
            else if (again)
            {
                again = false;
                if (choice == 0) StartFocus(lastLength, lastGoal, utc);
            }
        }

        /// <summary>Call this for every tick, before the cats' own.</summary>
        /// <param name="keys">How many keys were pressed since last time.</param>
        /// <param name="idle">Seconds since somebody touched the PC.</param>
        /// <param name="gone">She is out of sight.</param>
        /// <returns>Something to tell in a message, or null.</returns>
        public string Tick(double dt, DateTime now, int keys, double idle, bool gone, CatBrain cat, CatBrain friend)
        {
            Typing.Measure(paws ? keys : 0, dt);
            Diary.Tick(dt, now, !gone && cat.Asleep);

            bool open = Focus.Open;
            var up = Focus.Tick(now.ToUniversalTime());
            if (up != null)
            {
                Reward(up, open ? 0 : up.Minutes, now);
                if (!up.Late) { cat.Wake(); friend?.Wake(); }
            }
            if (Focus.TickRest(now.ToUniversalTime()))
            {
                again = true; askedFor = 0; Present = null;
                toSay.Add("The break is over. Ready for another round? Click me to tell.");
                cat.Meow(6);
            }
            if (Focus.OnBreak && idle < 60 && !gone && (toyIn -= dt) <= 0) { toyIn = Playtime * 2; Present = (Toss.Yarn, 0); }
            if (Question != null && (askedFor += dt) > Patience) { asking = null; again = false; }
            string synced = Sync.Tick(dt, now);
            if (synced != null) toSay.Add(synced);
            string remind = Reminders.Tick(now.ToUniversalTime());
            if (remind != null) { toSay.Add(remind); cat.Meow(6); }
            string weather = Weather.Tick(dt);
            if (weather != null) toSay.Add(weather);

            foreach (var c in new[] { cat, friend })
            {
                if (c == null) continue;
                c.Fondness = Diary.Bond;
                c.Focus = Focus.Running;
                c.Typing = Typing.Fast;
            }

            // The first time you are there after five in the morning, once she knows you.
            if (now.Hour >= 5 && idle < 2 && !gone && Diary.Bond > 0 && !Focus.Running && greeted != Stamp(now) && cat.Greet())
                set("Greeted", greeted = Stamp(now));

            if (toSay.Count == 0) return null;
            string all = string.Join(Environment.NewLine, toSay);
            toSay.Clear();
            return all;
        }

        static string Stamp(DateTime day) { return day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); }

        /// <summary>A short reminder for in a menu.</summary>
        public static string Title(Reminders.Item item)
        {
            string what = item.What == "" ? "a reminder" : item.What.Length > 30 ? item.What.Substring(0, 29) + "…" : item.What;
            return "Cancel " + Reminders.When(item.At) + ": " + what;
        }
    }
}
