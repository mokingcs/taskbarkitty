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
        public readonly Room Room;
        public readonly TypingPace Typing = new TypingPace();
        readonly Action<string, string> set;
        readonly List<string> toSay = new List<string>();
        bool paws;
        string greeted;
        string asking, lastGoal = "", lastSubject = "";       // the session she wants to know about, and what to go on with
        int lastLength;
        bool again;                         // she wants to know whether you go on
        double askedFor, toyIn;
        const double Patience = 30 * 60, Playtime = 45;

        /// <summary>Whether a cat is a he or a she. Loewie is a he, and so is any cat until you say otherwise.</summary>
        public bool Female { get { return Diary.Female; } set { Diary.Female = value; set("Female", value ? "1" : "0"); } }
        public bool SecondFemale { get { return secondFemale; } set { secondFemale = value; set("SecondFemale", value ? "1" : "0"); } }
        bool secondFemale;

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
            Room = new Room(get, set, Sync, post);
            Diary = new Diary(get, set, Journal);
            Diary.Female = get("Female") == "1"; secondFemale = get("SecondFemale") == "1";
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

        /// <summary>What came of a stretch of work.</summary>
        public sealed class Result { public int Minutes, Fish, Find = -1; public string Goal, Subject; }
        /// <summary>The last stretch, until you start another or have seen enough of it.</summary>
        public Result Last;
        /// <summary>Her window is open, and shows what came of it: no need for a message as well.</summary>
        public bool Watched;

        /// <param name="minutes">0 goes on until you stop.</param>
        public void StartFocus(int minutes, string goal, DateTime utc, string subject = "")
        {
            Finish(utc, true);                      // from one subject straight to the next
            asking = null; again = false; Present = null; Last = null;
            Focus.Start(minutes, utc, Study.Clip(goal, 80), subject);
        }

        // ---- your other PCs, and other people ----

        FocusTimer.Finished dropped;                // stopped on another PC, which should have kept it
        double droppedFor;
        int droppedAt;

        /// <summary>Goes along with what your other PCs did.</summary>
        void Share(TimerState heard, DateTime utc)
        {
            var mine = Focus.Shared;
            var now = TimerState.Merge(mine, heard);
            if (mine != null && now.Id == mine.Id)
            {
                if (now.Ended && Focus.Running) Drop(now, now.Seen);
                else if (!now.Ended) Focus.SeenAt(now.Seen, utc);
                return;
            }
            if (Focus.Running)
            {
                var until = now.Started < Focus.Started ? Focus.Started : now.Started < utc ? now.Started : utc;
                if (now.Turn > mine.Turn) Drop(now, until < mine.Seen ? until : mine.Seen);     // whoever began that one knew of this one
                else Finish(until, true);                                                       // both began one while they couldn't reach each other
            }
            asking = null; again = false; Present = null; Last = null;
            Focus.Adopt(now, utc);
        }

        void Drop(TimerState now, DateTime until)
        {
            dropped = new FocusTimer.Finished { Id = Focus.Shared.Id, Goal = Focus.Goal, Subject = Focus.Subject, Started = Focus.Started, Minutes = (int)Math.Max(0, Math.Min(Focus.Length == 0 ? FocusTimer.Longest : Focus.Length, (until - Focus.Started).TotalMinutes + 1e-6)) };
            droppedFor = 0; droppedAt = Sync.Times;
            Focus.Drop(now);
            Last = null;
            Sync.Hurry(15);
        }

        void KeepDropped()
        {
            var d = dropped; dropped = null;
            if (d.Minutes >= Study.Shortest && Journal.Get("s/" + d.Id) == null) Study.Log(d.Minutes, d.Goal, d.Started, Study.DayOf(d.Started.ToLocalTime()), d.Subject, d.Id);
        }

        /// <summary>Hands over what others sent, once you are there and not in the middle of something.</summary>
        void Unpack(double idle, bool gone, CatBrain cat)
        {
            if (Room.Gifts.Count == 0 || idle > 60 || gone) return;
            var gift = Room.Gifts[0];
            if (Focus.Running)
            {
                foreach (var g in Room.Gifts.Where(g => g.Nudge).ToList()) Room.Accept(g);              // you are at it already
                return;
            }
            if (Present != null) return;
            Room.Accept(gift);
            if (gift.Nudge) { cat.Meow(6); toSay.Add(gift.From + " wonders if you feel like studying."); }
            else { Present = (Toss.Treat, -1); toSay.Add(gift.From + " sent a treat!"); }
        }

        /// <summary>What you studied last, or the first on your list, or empty.</summary>
        public string Usual
        {
            get
            {
                var all = Study.Subjects;
                return Study.Sessions.Select(s => s.Subject).LastOrDefault(all.Contains) ?? all.FirstOrDefault() ?? "";
            }
        }

        /// <summary>One line for in a menu, that starts or stops the usual.</summary>
        public string StudyTitle(DateTime utc)
        {
            if (!Focus.Running) return Usual == "" ? "Study\u2026" : "Start " + Usual;
            return "Stop " + (Focus.Subject == "" ? "" : Focus.Subject + " ") + "(" + (Focus.Open ? Focus.MinutesDone(utc) + " min so far)" : Focus.MinutesLeft(utc) + " min left)");
        }

        public void StopFocus(DateTime utc) { Finish(utc, false); }

        void Finish(DateTime utc, bool goesOn)
        {
            bool open = Focus.Open;
            int length = Focus.Length;
            var f = Focus.Stop(utc);
            if (f != null) Reward(f, open ? 0 : length, utc.ToLocalTime(), goesOn);
        }

        /// <param name="goesOn">The next stretch starts at once, so there is no break and nothing to ask.</param>
        void Reward(FocusTimer.Finished f, int length, DateTime now, bool goesOn = false)
        {
            if (f.Minutes < Study.Shortest) return;
            var day = Study.DayOf(f.Started.ToLocalTime());
            int before = Study.DaysThisWeek(day), fish = Study.FishFor(f.Minutes);
            string id = Study.Log(f.Minutes, f.Goal, f.Started, day, f.Subject, f.Id);
            if (fish > 0 && !f.Elsewhere) Did(Deed.Studied, now, fish);
            if (f.Goal != "" && !goesOn) { asking = id; askedFor = 0; }
            lastGoal = f.Goal; lastSubject = f.Subject; lastLength = length;
            Last = new Result { Minutes = f.Minutes, Fish = fish, Goal = f.Goal, Subject = f.Subject };
            if (f.Late) return;                     // that was a break already

            var said = new List<string> { Study.Long(f.Minutes) + (fish > 0 ? " done. Time for a break!" : " done.") };
            if (fish > 0)
            {
                int days = Study.DaysThisWeek(day);
                bool reached = Study.Target > 0 && days > before && days == Study.Target;
                if (reached) said.Add("That makes " + days + " days this week, just as you planned!");
                int find = Collection.Find(day, reached, f.Id);
                said.Add("I earned " + (fish == 1 ? "a golden fish" : fish + " golden fish") + " and found you " + Collection.Finds[find] + ".");
                Last.Find = find;
                Present = (Toss.Gift, find);
                if (!goesOn) Focus.Rest(f.Minutes >= 50 ? 10 : 5, now.ToUniversalTime());
                toyIn = Playtime;
            }
            if (asking != null) said.Add("Did you finish \"" + Study.Short(f.Goal) + "\"? Click me to tell.");
            if (!Watched) toSay.Add(string.Join(" ", said));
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
                if (choice == 0) StartFocus(lastLength, lastGoal, utc, lastSubject);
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
            // After a night's sleep another PC may know better how it went on.
            bool wait = Focus.Missed(now.ToUniversalTime()) && Room.Wait();
            if (Room.Timer != null) { var t = Room.Timer; Room.Timer = null; Share(t, now.ToUniversalTime()); }
            if (!wait && !Focus.Missed(now.ToUniversalTime())) Room.Waited();
            var up = wait ? null : Focus.Tick(now.ToUniversalTime());
            if (up != null)
            {
                up.Elsewhere = !up.Mine;                // the PC it began on counts it for your friendship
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
            // Answered on another PC.
            if (asking != null && Journal.Get(asking)?.Split(',')[3] is string known && known != "0") asking = null;
            if (dropped != null && (droppedFor += dt) > 180 && Sync.Times > droppedAt) KeepDropped();
            else if (dropped != null && droppedFor > 170) Sync.Hurry(0);
            string room = Room.Tick(dt, now, Focus.Shared, idle > 120);
            if (room != null) toSay.Add(room);
            Unpack(idle, gone, cat);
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
