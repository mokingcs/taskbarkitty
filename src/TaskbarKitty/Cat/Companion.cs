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
        public readonly Care Care;
        public readonly Buddies Buddies;
        public readonly Shop Shop;
        public readonly TypingPace Typing = new TypingPace();
        readonly Func<string, string> get;
        readonly Action<string, string> set;
        double leftFor;                     // seconds you had not touched the PC when you came back to it
        DateTime left, back;                // and when that was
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
            this.get = get; this.set = set;
            string device = get("Device");
            bool fresh = device == "" && get("Today") == "" && (get("Born") == "" || get("Born") == Stamp(DateTime.Today));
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
            Care = new Care(get, set);
            Buddies = new Buddies(Journal);
            Shop = new Shop(get, set, Journal, Study);
            if (get("Counted") == "") set("Counted", Stamp(DateTime.Today));
            // Settings that got lost don't make her a new cat.
            if (fresh && Study.Sessions.Count == 0 && Diary.Points == 0) set("Welcome", "1");
        }

        /// <summary>She has just moved in, and you haven't been introduced yet.</summary>
        public bool New { get { return get("Welcome") == "1"; } }
        public void Welcomed() { if (New) set("Welcome", "0"); }
        /// <summary>The day from which treats, pets and games are counted here.</summary>
        public string Counted { get { return get("Counted"); } }

        /// <summary>Sends a friend a treat or a nudge.</summary>
        public void Give(string to, bool nudge)
        {
            if (!Room.Give(to, nudge) || nudge) return;
            Care.SentTreat(DateTime.Today);
            Closer("gave", to);
        }

        /// <summary>Gives a friend one of your spare finds. It stays here until the server has passed it on.</summary>
        /// <returns>What to say about it, or null when it makes no sense.</returns>
        public string GiveFind(string to, int find)
        {
            var friend = Room.Friends.FirstOrDefault(f => f.Login == to);
            if (friend == null || find < 0 || find >= Collection.Finds.Length) return null;
            if (Collection.Counts[find] - Room.Sending(find) < 2) return "That is the only one, so it stays here.";
            if (!Room.Give(to, false, find)) return friend.Name + " can't get anything more right now. Try again in a few minutes.";
            Care.SentTreat(DateTime.Today);
            Closer("gave", to);
            return friend.Name + " gets " + Collection.Finds[find] + " in the next break.";
        }

        void Delivered()
        {
            foreach (var p in Room.Parcels)
                if (p.Arrived) Journal.Set("c/" + p.Id + "/swap" + p.Find, "1");            // as the server wrote it down
                else toSay.Add(p.Name + " can't get " + Collection.Finds[p.Find] + " right now, so it stays here.");
            Room.Parcels.Clear();
        }

        void Closer(string what, string login) { string said = Buddies.Note(what, login); if (said != null) toSay.Add(said); }

        /// <summary>Today's wishes, which there are only when you look after her.</summary>
        public List<Care.Wish> Wishes(DateTime now, bool calm)
        {
            int studied = Study.Sessions.Where(s => s.Day >= now.Date.AddDays(-1) && s.Utc.ToLocalTime().Date == now.Date).Sum(s => s.Minutes);
            return Care.Wishes(now, Diary, studied, Room.Friends.Count > 0, calm);
        }
        public bool Granted(DateTime now) { return Journal.Get("g/" + Care.Reward(now)) != null; }

        // Who was still there with you after a quarter of an hour.
        readonly HashSet<string> company = new HashSet<string>();
        string companyIn;
        double lookIn;                      // seconds until she looks at her wishes again

        void Accompany(DateTime utc)
        {
            string id = Focus.Shared?.Id;
            if (companyIn != id) { company.Clear(); companyIn = id; }
            if (Focus.Running && utc - Focus.Started >= TimeSpan.FromMinutes(Study.Worth)) foreach (var f in Room.Friends) if (f.Together && Room.Busy(f, utc)) company.Add(f.Login);
        }

        /// <summary>She paws along with fast typing.</summary>
        public bool Paws { get { return paws; } set { paws = value; set("Typing", value ? "1" : "0"); } }

        /// <summary>Her hats in the order of the <see cref="Hat"/>s, with nothing for the ones she hasn't earned yet.</summary>
        public string[] Hats
        {
            get
            {
                var all = new[] { "By season", "No hat", "Winter", "Summer", "Autumn", "Witch", "Party", "Bow", "Crown", "Flower wreath", "Graduate's cap" };
                if (Diary.Bond < Diary.BowAt) all[1 + (int)Hat.Bow] = null;
                if (Diary.Bond < Diary.CrownAt) all[1 + (int)Hat.Crown] = null;
                foreach (var hat in new[] { Hat.Wreath, Hat.Cap }) if (!Shop.Has(hat)) all[1 + (int)hat] = null;
                return all;
            }
        }

        public void Did(Deed what) { Did(what, DateTime.Now); }

        void Did(Deed what, DateTime now, int times = 1)
        {
            if (what == Deed.Feasted) { Study.Feed(); Cheer(); }
            Care.Note(what);
            string said = Diary.Note(what, now, times);
            if (said != null) toSay.Add(said);
        }

        // ---- something to be happy about ----

        double cheer;                       // seconds in which she still wants to run around

        /// <summary>She runs around, as soon as she has a moment. Never while you study.</summary>
        public void Cheer() { cheer = 30; }

        /// <summary>Something on your list is done.</summary>
        public void Finish(string todo)
        {
            if (!Study.Todos.Any(t => t.Id == todo)) return;
            Study.EndTodo(todo, true);
            Cheer();
        }

        // ---- studying ----

        /// <summary>Something for her to put down next to her: a find, or yarn to play with in the break. Set back to null by who does it.</summary>
        public (Toss What, int Find)? Present;

        /// <summary>What came of a stretch of work.</summary>
        public sealed class Result
        {
            public int Minutes, Fish, Find = -1; public string Id, Goal, Subject;
            /// <summary>How long it was until you last touched the PC, or 0 when you were there all the time, and when that was.</summary>
            public int Until; public DateTime Left;
            /// <summary>So many hours, all together or of this subject, or null. And what she says to how it went, or null.</summary>
            public string Proud, Reply;
        }
        /// <summary>The last stretch, until you start another or have seen enough of it.</summary>
        public Result Last;
        /// <summary>Her window is open, and shows what came of it: no need for a message as well.</summary>
        public bool Watched;

        /// <param name="minutes">0 goes on until you stop.</param>
        public void StartFocus(int minutes, string goal, DateTime utc, string subject = "", Rounds rounds = null, DateTime? begin = null)
        {
            Finish(utc, true);                      // from one subject straight to the next
            asking = null; again = false; Present = null; Last = null;
            Focus.Start(minutes, utc, Study.Clip(goal, 80), subject, rounds, begin);
            leftFor = 0;
        }

        /// <summary>A few stretches with breaks in between.</summary>
        public void StartRounds(Rounds rounds, string goal, DateTime utc, string subject)
        {
            set("RoundsLast", string.Join(",", rounds.Of, rounds.Work, rounds.Break, rounds.Last));
            StartFocus(rounds.Work, goal, utc, subject, rounds);
        }

        /// <summary>What you chose the last time: how many, and the minutes of work, of a break and of the last break.</summary>
        public int[] UsualRounds
        {
            get
            {
                var p = get("RoundsLast").Split(',').Select(s => int.TryParse(s, out int n) ? n : 0).ToArray();
                return p.Length == 4 && Rounds.Make(p[0], p[1], p[2], p[3]) != null ? p : new[] { 4, 25, 5, 15 };
            }
        }

        /// <summary>Enough of this break. In the middle of rounds the next one begins.</summary>
        public void EndBreak(DateTime utc) { if (Focus.More) Next(utc, utc); else Focus.EndRest(); }
        public void EndBreak() { EndBreak(DateTime.UtcNow); }
        public void StopRounds() { Focus.StopRounds(); }

        void Next(DateTime begin, DateTime utc) { asking = null; again = false; Present = null; Last = null; leftFor = 0; Focus.NextRound(begin, utc); }

        // ---- together with others ----

        string hosting, invited;                    // a session of your own that the server doesn't know yet, and one you haven't answered
        readonly HashSet<string> invitations = new HashSet<string>();
        string partySubject = "";

        /// <summary>Everybody on the server gets a message, and it starts in two minutes.</summary>
        public void StudyTogether(int minutes, string subject) { if (Shown && Room.Newer && minutes >= Party.Least && minutes <= FocusTimer.Longest) { partySubject = subject; hosting = Room.Invite(minutes); } }

        /// <returns>What went wrong, or null.</returns>
        public string JoinParty(string id, string subject, DateTime utc)
        {
            var p = Room.Parties.FirstOrDefault(x => x.Id == id);
            if (invited == id) invited = null;
            int left = p == null ? 0 : utc < p.Start ? p.Minutes : (int)(p.End - utc).TotalMinutes;
            if (left < Party.Least) return "That one is nearly over. Start one yourself!";
            if (!Shown) return "You chose not to show friends when you study. Turn that on first, under Settings.";
            int rest = p.Minutes >= 50 ? 10 : 5;
            StartFocus(left, "", utc, subject, Rounds.Make(1, left, rest, rest), p.End.AddMinutes(-left));
            Room.Join(id);
            return null;
        }

        void Meet(DateTime utc, bool gone)
        {
            if (hosting != null && Room.Parties.Any(p => p.Id == hosting)) { string id = hosting; hosting = null; invitations.Add(id); JoinParty(id, partySubject, utc); }
            if (invited != null && !Room.Parties.Any(p => p.Id == invited && p.Start.AddMinutes(5) > utc)) invited = null;
            if (gone || Focus.Running || !Shown) return;
            foreach (var p in Room.Parties.Where(p => p.From != Room.Me && !p.Who.Contains(Room.Me) && utc < p.Start && invitations.Add(p.Id)))
            {
                invited = p.Id;
                toSay.Add(NameOf(p.From) + " is about to study for " + Study.Long(p.Minutes) + ". Click me to join.");
            }
        }

        static string NameOf(string login) { return new Friend { Login = login }.Name; }

        /// <summary>Whether your friends see that you study, what, and how much. Kept on the server, so that it holds for all your PCs.</summary>
        public bool Shown
        {
            get { return Journal.Get("p/show")?.Split(',')[1] != "0"; }
            set { Journal.Change("p/show", value ? "1" : "0"); Sync.Hurry(0); }
        }

        /// <summary>The week's goal of everybody together was reached: the same find for each of you, and only once.</summary>
        void Celebrate(string week, DateTime now)
        {
            string id = Rounds.Name("goal " + week);
            if (Journal.Get("g/" + id) != null || !Records.Day(week, out var day)) return;
            int find = Collection.Find(day, false, id);
            Present = (Toss.Gift, find);
            toSay.Add("You all did it: this week's goal is reached! Everybody's cat found " + Collection.Finds[find] + ".");
        }

        // ---- exams ----

        /// <summary>Said once a day, in the last week only. Afterwards there is a treat.</summary>
        void Exams(DateTime now)
        {
            if (get("ExamTold") == Stamp(now)) return;
            set("ExamTold", Stamp(now));
            foreach (var e in Study.Exams.OrderBy(e => e.Value))
            {
                if (!Study.Subjects.Contains(e.Key)) continue;           // off the list here
                int days = (e.Value - now.Date).Days;
                string id = Uri.EscapeDataString(e.Key) + Records.Day(e.Value), over = get("ExamsOver");
                if (days == 0) toSay.Add("Your " + e.Key + " exam is today. Good luck, you can do this!");
                else if (days < 0 && days >= -3 && !over.Split(',').Contains(id)) { set("ExamsOver", string.Join(",", new[] { id }.Concat(over.Split(',')).Take(10))); toSay.Add("Your " + e.Key + " exam is behind you. Time for a treat!"); Present = (Toss.Treat, -1); }
                else if (days > 0 && days <= 7) toSay.Add(e.Key + " exam " + (days == 1 ? "tomorrow." : "in " + days + " days."));
            }
        }

        // ---- sounds while you study ----

        /// <summary>0 none, or one of the <see cref="Ambience.Kinds"/>.</summary>
        public int Noise { get { return Whole("Noise", 0, Ambience.Kinds.Length - 1); } set { set("Noise", value.ToString()); } }
        /// <summary>From 0 to 100.</summary>
        public int Loudness { get { return Whole("Loudness", 40, 100); } set { set("Loudness", value.ToString()); } }
        double trying;
        /// <summary>Lets you hear it for a moment.</summary>
        public void TryNoise() { trying = 6; }
        /// <summary>What should be heard now.</summary>
        public int NoiseNow(DateTime now) { return trying > 0 || Focus.Running && Focus.Started <= now.ToUniversalTime() && !Quiet.Silent(now) ? Noise : 0; }
        int Whole(string name, int fallback, int most) { return int.TryParse(get(name), out int n) && n >= 0 && n <= most ? n : fallback; }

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
            else if (gift.Find >= 0)
            {
                string key = "g/" + gift.Id, what = Records.Day(Study.DayOf(DateTime.Now)) + "," + gift.Find;
                if (Records.Valid(key, what)) Journal.Set(key, what);           // the server wrote it down too, under the same name
                Present = (Toss.Gift, gift.Find); toSay.Add(gift.From + " sent you " + Collection.Finds[gift.Find] + "!"); Closer("got", gift.Login);
            }
            else { Present = (Toss.Treat, -1); toSay.Add(gift.From + " sent a treat!"); Closer("got", gift.Login); }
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
            return "Stop " + (Focus.Subject == "" ? "" : Focus.Subject + " ") + "(" + (Focus.Open ? Focus.MinutesDone(utc) + " min so far)" : Focus.MinutesLeft(utc) + " min left" + (Focus.Plan != null && Focus.Plan.Of > 1 ? ", round " + Focus.Plan.Round + " of " + Focus.Plan.Of : "") + ")");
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
            int proud = Study.Milestones(Study.Worked), proudOf = Study.Milestones(Of(f.Subject));
            string id = Study.Log(f.Minutes, f.Goal, f.Started, day, f.Subject, f.Id);
            if (fish > 0 && !f.Elsewhere) Did(Deed.Studied, now, fish);
            if (companyIn == f.Id && !f.Elsewhere && f.Minutes >= Study.Worth) foreach (string login in company) Closer("with", login);
            company.Clear();
            bool more = Focus.More;                 // the same goal goes on in the next round
            if (f.Goal != "" && !goesOn && !more) { asking = id; askedFor = 0; }
            lastGoal = f.Goal; lastSubject = f.Subject; lastLength = length;
            Last = new Result { Id = id, Minutes = f.Minutes, Fish = fish, Goal = f.Goal, Subject = f.Subject };
            if (Study.Milestones(Study.Worked) is int all && all > proud) Last.Proud = Study.Milestone(all) + " hours of studying, all together! That earns " + Study.Proud * (all - proud) + " golden fish more.";
            else if (f.Subject != "" && Study.Milestones(Of(f.Subject)) is int some && some > proudOf) Last.Proud = Study.Milestone(some) + " hours of " + f.Subject + "!";
            if (Last.Proud != null) Cheer();
            // You forgot to stop it, or read a book: she only asks. Not after a countdown that ran out, which was meant to be that long.
            int until = (int)(left - f.Started).TotalMinutes;
            if (leftFor >= 600 && now.ToUniversalTime() - back < TimeSpan.FromMinutes(5) && until >= Study.Shortest && until <= f.Minutes - 10 && f.Minutes != length && !f.Late) { Last.Until = until; Last.Left = left; }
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
                if (!goesOn && !Focus.RestAsPlanned()) Focus.Rest(f.Minutes >= 50 ? 10 : 5, now.ToUniversalTime());
                toyIn = Playtime;
            }
            else if (!goesOn && Focus.RestAsPlanned()) said[0] = Study.Long(f.Minutes) + " done. Time for a break!";
            if (Last.Proud != null) said.Add(Last.Proud);
            if (more) said.Add("Round " + (Focus.Plan.Round + 1) + " of " + Focus.Plan.Of + " starts by itself.");
            if (Last.Until > 0) said.Add("You last touched this PC at " + left.ToLocalTime().ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture) + ". If you stopped then, say so under Timer.");
            if (asking != null) said.Add("Did you finish \"" + Study.Short(f.Goal) + "\"? Click me to tell.");
            if (!Watched) toSay.Add(string.Join(" ", said));
        }

        int Of(string subject) { return Study.Sessions.Where(s => s.Subject == subject).Sum(s => s.Minutes); }

        /// <summary>You did stop when you last touched the PC.</summary>
        public void StoppedThen() { if (Last != null && Last.Until > 0) { Study.Correct(Last.Id, Last.Until, Last.Subject); Last.Minutes = Last.Until; Last.Until = 0; } }

        /// <summary>What she is waiting to hear, or null. A click on her brings it up.</summary>
        public string Question
        {
            get
            {
                if (asking != null) return "Did you finish \"" + Study.Short(lastGoal) + "\"?";
                if (again) return "Ready for another round?";
                var p = invited == null || Focus.Running ? null : Room.Parties.FirstOrDefault(x => x.Id == invited);
                return p == null ? null : "Study with " + NameOf(p.From) + " for " + Study.Long(p.Minutes) + "?";
            }
        }

        public string[] Answers { get { return asking != null ? new[] { "Yes!", "Partly", "Not yet" } : new[] { "Yes", "Not now" }; } }

        /// <param name="choice">Which of the <see cref="Answers"/>, or below 0 when the question was closed.</param>
        public void Answer(int choice, DateTime utc)
        {
            if (asking != null)
            {
                if (choice == 0) foreach (var t in Study.Todos.Where(t => t.Text == lastGoal && t.Subject == lastSubject).Take(1)) Study.EndTodo(t.Id, true);
                if (choice >= 0) Study.Tell(asking, choice == 0 ? Outcome.Done : choice == 1 ? Outcome.Partly : Outcome.NotYet);
                string reply = choice == 0 ? "You finished \"" + Study.Short(lastGoal) + "\"! " + (Study.Pays(asking) ? "That earns another golden fish." : "Well done.")
                    : choice == 1 ? "A good part of it is done, and that counts." : "That happens. The time you put in still counts.";
                if (choice >= 0 && Last != null && Last.Id == asking) Last.Reply = reply;
                if (choice == 0) { Cheer(); if (!Watched) toSay.Add(reply); }
                if (choice == 0) lastGoal = "";         // the next round is for something else
                asking = null;
            }
            else if (again)
            {
                again = false;
                if (choice == 0) StartFocus(lastLength, lastGoal, utc, lastSubject, Focus.Plan != null && Focus.Plan.Of > 1 ? Focus.Plan.Again() : null);
            }
            else if (invited != null)
            {
                string id = invited; invited = null;
                string wrong = choice == 0 ? JoinParty(id, Usual, utc) : null;
                if (wrong != null) toSay.Add(wrong);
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

            if (idle >= 600) { left = now.ToUniversalTime().AddSeconds(-idle); leftFor = idle; back = now.ToUniversalTime(); }
            if (trying > 0) trying -= dt;
            bool open = Focus.Open;
            // After a night's sleep another PC may know better how it went on.
            bool wait = Focus.Missed(now.ToUniversalTime()) && Room.Wait();
            if (Room.Timer != null) { var t = Room.Timer; Room.Timer = null; Share(t, now.ToUniversalTime()); Focus.Hear(Room.Plan, now.ToUniversalTime()); }
            if (!wait && !Focus.Missed(now.ToUniversalTime())) Room.Waited();
            Accompany(now.ToUniversalTime());
            var up = wait ? null : Focus.Tick(now.ToUniversalTime());
            if (up != null)
            {
                up.Elsewhere = !up.Mine;                // the PC it began on counts it for your friendship
                Reward(up, open ? 0 : up.Minutes, now);
                if (!up.Late) { cat.Wake(); friend?.Wake(); }
            }
            if (Focus.TickRest(now.ToUniversalTime()))
            {
                if (Focus.More)
                {
                    Next(Focus.RestEnds, now.ToUniversalTime());
                    if (!Watched) toSay.Add("Round " + Focus.Plan.Round + " of " + Focus.Plan.Of + ". Here we go!");
                }
                else
                {
                again = true; askedFor = 0; Present = null;
                toSay.Add("The break is over. Ready for another round? Click me to tell.");
                cat.Meow(6);
                }
            }
            if (Focus.OnBreak && !cat.Calm && idle < 60 && !gone && (toyIn -= dt) <= 0) { toyIn = Playtime * 2; Present = (Toss.Yarn, 0); }
            if ((asking != null || again) && (askedFor += dt) > Patience) { asking = null; again = false; }
            // Answered on another PC.
            if (asking != null && Journal.Get(asking)?.Split(',')[3] is string known && known != "0") asking = null;
            if (dropped != null && (droppedFor += dt) > 180 && Sync.Times > droppedAt) KeepDropped();
            else if (dropped != null && droppedFor > 170) Sync.Hurry(0);
            string room = Room.Tick(dt, now, Focus.Shared, idle > 120, Focus.Plan);
            if (room != null) toSay.Add(room);
            Delivered();
            Unpack(idle, gone, cat);
            Meet(now.ToUniversalTime(), gone || idle > 120);
            if (Room.Reached != null) { string week = Room.Reached; if (!Focus.Running && Present == null) { Room.Reached = null; Celebrate(week, now); } }
            if (now.Hour >= 5 && idle < 2 && !gone && !Focus.Running && Present == null) Exams(now);
            if (Care.On)
            {
                bool there = idle < 120 && !gone && !Focus.Running;
                string wants = Care.Tick(dt, there, cat.Calm, Quiet.Silent(now));
                if (wants != null) { cat.Meow(4); if (!Watched) toSay.Add(wants); }
                if ((lookIn -= dt) <= 0) lookIn = 2;
                if (there && lookIn == 2 && Present == null && !Granted(now) && Wishes(now, cat.Calm).All(w => w.Done))
                {
                    int find = Collection.Find(now.Date, false, Care.Reward(now));
                    Present = (Toss.Gift, find);
                    toSay.Add("All my wishes came true today! I found you " + Collection.Finds[find] + ".");
                }
            }
            string synced = Sync.Tick(dt, now);
            if (synced != null) toSay.Add(synced);
            string saved = Journal.Tick(dt);
            if (saved != null) toSay.Add(saved);
            string remind = Reminders.Tick(now.ToUniversalTime());
            if (remind != null) { toSay.Add(remind); cat.Meow(6); }
            string weather = Weather.Tick(dt);
            if (weather != null) toSay.Add(weather);

            foreach (var c in new[] { cat, friend })
            {
                if (c == null) continue;
                c.Fondness = Math.Min(4, Diary.Bond);
                c.Focus = Focus.Running;
                c.Typing = Typing.Fast;
            }

            Shop.Lay();
            if (Focus.Running) cheer = 0;
            else if (cheer > 0 && ((cheer -= dt) <= 0 || !gone && cat.Celebrate())) cheer = 0;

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
