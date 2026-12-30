using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TaskbarKitty
{
    /// <summary>
    /// The timer as all your PCs know it. Two versions can be put together in any order: every start gets a higher turn than whatever
    /// that PC had heard of, a stretch that has ended stays ended, and it was last seen by whoever saw it last.
    /// </summary>
    public sealed class TimerState
    {
        const int LongestText = 1100;
        public int Turn, Length;
        public string Id = "", Goal = "", Subject = "";
        public DateTime Started, Seen;
        public bool Ended;

        /// <returns>Null when it is none.</returns>
        public static TimerState Read(string text)
        {
            var p = text.Split(',');
            if (text.Length > LongestText || p.Length != 8 || p[1].Length < 8 || p[1].Length > 20 || !p[1].All(ch => ch < 128 && char.IsLetterOrDigit(ch))) return null;
            if (!Records.Number(p[0], out long turn) || turn > 1000000000 || !Moment.Read(p[2], out var started) || !Moment.Read(p[4], out var seen)) return null;
            if (!Records.Number(p[3], out long length) || length > FocusTimer.Longest || p[5] != "0" && p[5] != "1") return null;
            return new TimerState { Turn = (int)turn, Id = p[1], Started = started, Length = (int)length, Seen = seen, Ended = p[5] == "1", Goal = Uri.UnescapeDataString(p[6]), Subject = Uri.UnescapeDataString(p[7]) };
        }

        public override string ToString() { return Text(true); }

        /// <param name="seen">With when it was last seen, which changes all the time.</param>
        public string Text(bool seen)
        {
            return string.Join(",", Turn.ToString(CultureInfo.InvariantCulture), Id, Moment.Write(Started), Length.ToString(CultureInfo.InvariantCulture), seen ? Moment.Write(Seen) : "0", Ended ? "1" : "0", Uri.EscapeDataString(Goal), Uri.EscapeDataString(Subject));
        }

        public static TimerState Merge(TimerState a, TimerState b)
        {
            if (a == null || b == null) return a ?? b;
            if (a.Id == b.Id)
            {
                var stays = a.Ended != b.Ended ? (a.Ended ? a : b) : a.Turn != b.Turn ? (a.Turn > b.Turn ? a : b) : string.CompareOrdinal(a.Text(false), b.Text(false)) >= 0 ? a : b;
                // Where it ended is where it ended. While it runs, any PC that is awake keeps it going.
                if (stays.Ended && !(a.Ended && b.Ended)) return stays;
                var both = Read(stays.ToString()); both.Seen = a.Seen > b.Seen ? a.Seen : b.Seen;
                return both;
            }
            if (a.Turn != b.Turn) return a.Turn > b.Turn ? a : b;
            if (a.Started != b.Started) return a.Started > b.Started ? a : b;
            return string.CompareOrdinal(a.Id, b.Id) > 0 ? a : b;
        }
    }

    /// <summary>Somebody else on your server.</summary>
    public sealed class Friend
    {
        /// <summary>Their name in the server's list.</summary>
        public string Login;
        public string Cat, Look, Subject;
        public bool Female, Studying, MayTreat, MayNudge;
        /// <summary>You are studying together.</summary>
        public bool Together;
        public int Hat, Length, Today, Week;
        public DateTime Started;
        public string Name { get { return Login.Length == 0 ? "" : char.ToUpperInvariant(Login[0]) + Login.Substring(1); } }

        /// <summary>One line in the server's answer.</summary>
        public string Text()
        {
            return string.Join(",", Login, Uri.EscapeDataString(Cat), Female ? "1" : "0", Uri.EscapeDataString(Look), N(Hat), Studying ? "1" : "0", Moment.Write(Started), N(Length), Uri.EscapeDataString(Subject), N(Today), N(Week), MayTreat ? "1" : "0", MayNudge ? "1" : "0");
        }

        static string N(int n) { return n.ToString(CultureInfo.InvariantCulture); }

        /// <returns>Null when it makes no sense.</returns>
        public static Friend Read(string text)
        {
            var p = text.Split(',');
            if (p.Length < 13 || p[0] == "" || p[0].Length > 30 || !Moment.Read(p[6], out var started)) return null;
            var n = new long[4]; int at = 0;
            foreach (int i in new[] { 4, 7, 9, 10 }) if (!Records.Number(p[i], out n[at++]) || n[at - 1] > 1000000) return null;
            return new Friend
            {
                Login = p[0], Cat = Room.Clean(p[1], Room.LongestName), Female = p[2] == "1", Look = Room.Clean(p[3], 60), Hat = n[0] <= Room.LastHat ? (int)n[0] : 0, Studying = p[5] == "1", Started = started,
                Length = (int)Math.Min(n[1], FocusTimer.Longest), Subject = Room.Clean(p[8], 30), Today = (int)n[2], Week = (int)n[3], MayTreat = p[11] == "1", MayNudge = p[12] == "1",
            };
        }
    }

    /// <summary>Something another person sent.</summary>
    public sealed class Gift
    {
        public string Id, From, Login; public bool Nudge;
        /// <summary>One of the <see cref="Collection.Finds"/>, or -1 for a treat.</summary>
        public int Find = -1;
    }

    /// <summary>A find that was on its way to somebody else.</summary>
    public sealed class Parcel
    {
        public string Id, Login; public int Find;
        /// <summary>The server has passed it on. Otherwise it is still yours.</summary>
        public bool Arrived;
        public string Name { get { return new Friend { Login = Login }.Name; } }
    }

    /// <summary>A stretch of work that everybody on the server can join.</summary>
    public sealed class Party
    {
        /// <summary>How long before the start others can say yes, and the least that must be left to still join.</summary>
        public const int Lobby = 2, Least = 5;
        public string Id, From;
        public DateTime Start;
        public int Minutes;
        public List<string> Who = new List<string>();
        public DateTime End { get { return Start.AddMinutes(Minutes); } }

        public override string ToString() { return string.Join(",", Id, From, Moment.Write(Start), Minutes.ToString(CultureInfo.InvariantCulture), string.Join("+", Who)); }

        public static Party Read(string text)
        {
            var p = text.Split(',');
            if (p.Length != 5 || p[0].Length < 8 || p[0].Length > 20 || p[1] == "" || !Moment.Read(p[2], out var start) || !Records.Number(p[3], out long minutes) || minutes < Least || minutes > FocusTimer.Longest) return null;
            return new Party { Id = p[0], From = p[1], Start = start, Minutes = (int)minutes, Who = p[4].Split('+').Where(w => w != "").Take(50).ToList() };
        }
    }

    /// <summary>
    /// What happens right now: your timer on all your PCs, who else is studying, and what they send you. It is asked of the same server
    /// as the <see cref="Sync"/>, but apart from it, as none of this is worth keeping. A server from before there were rooms doesn't know it.
    /// The letter has a first line, then "word=value" on each line.
    /// </summary>
    public sealed class Room
    {
        public const string Hello = "kittyroom1", NothingThere = "there is nothing at that address";
        public const int LongestName = 20, LastHat = 9, HatsBefore = 7, LongestLetter = 64 << 10;
        const double Often = 20, Watching = 8, Seldom = 60, Patience = 120;

        readonly Func<string, string> get;
        readonly Action<string, string> set;
        readonly Sync sync;
        readonly Func<string, string, byte[], byte[]> post;
        readonly List<string> got = new List<string>();                     // to tell the server
        readonly HashSet<string> had = new HashSet<string>();
        readonly List<string> gifts = new List<string>();                   // on their way
        Task<Answer> asking;
        internal Task Asking { get { return asking; } }                     // for the tests
        string link = "", sentCard = "", sentTimer = "";
        double next, waiting = -1;
        DateTime ticked;
        bool visitors, board, tooOld, wasAway, stale;

        sealed class Answer { public string Problem; public string[] Lines; public List<string> Got, Gifts, Asked; }

        public Room(Func<string, string> get, Action<string, string> set, Sync sync, Func<string, string, byte[], byte[]> post)
        {
            this.get = get; this.set = set; this.sync = sync; this.post = post;
            visitors = get("Visitors") != "0"; board = get("Leaderboard") != "0";
        }

        /// <summary>How your cat looks to others. See <see cref="CardOf"/>.</summary>
        public Func<string> Card = () => CardOf("", false, "", 0);
        public static string CardOf(string name, bool female, string look, int hat) { return string.Join(",", Uri.EscapeDataString(name), female ? "1" : "0", Uri.EscapeDataString(look), hat.ToString(CultureInfo.InvariantCulture)); }

        public bool On { get { return sync.Address != ""; } }
        /// <summary>Why there are no friends to see, or null.</summary>
        public string Trouble { get; private set; }
        /// <summary>The server has answered.</summary>
        public bool Open { get; private set; }
        public List<Friend> Friends { get; private set; } = new List<Friend>();
        /// <summary>Your own name on the server.</summary>
        public string Me { get; private set; } = "";
        /// <summary>What the server made of the timer. Set back to null by who looked at it.</summary>
        public TimerState Timer;
        /// <summary>The rounds that timer is a part of, or null.</summary>
        public Rounds Plan;
        public readonly List<Gift> Gifts = new List<Gift>();
        /// <summary>The server knows of goals and of studying together.</summary>
        public bool Newer { get; private set; }
        int hats = HatsBefore;              // the last hat the server knows: one from before the others refuses the whole letter for a newer one
        /// <summary>How many of the finds the server can pass on. None for one from before that: it would refuse the whole letter.</summary>
        public int Finds { get; private set; }
        /// <summary>What you all want to reach this week, in hours, or 0, and the minutes you have.</summary>
        public int Goal { get; private set; }
        public int GoalMinutes { get; private set; }
        /// <summary>The week in which it was reached, or null. Set back to null by who looked at it.</summary>
        public string Reached;
        public List<Party> Parties { get; private set; } = new List<Party>();
        readonly List<string> ask = new List<string>();                     // whole lines, on their way

        public void SetGoal(int hours) { Goal = hours; Ask("goal=" + hours.ToString(CultureInfo.InvariantCulture)); }
        /// <returns>The name of what will be there once the server has answered.</returns>
        public string Invite(int minutes) { string id = Journal.NewId(); Ask("together=" + id + "," + minutes.ToString(CultureInfo.InvariantCulture)); return id; }
        public void Join(string id) { Ask("join=" + id); }
        void Ask(string line) { ask.Add(line); next = 0; }
        /// <summary>The page with friends is open.</summary>
        public bool Watched;
        /// <summary>Friends' cats come and sleep on your taskbar while they study.</summary>
        public bool Visitors { get { return visitors; } set { visitors = value; set("Visitors", value ? "1" : "0"); } }

        /// <summary>You want to see who studied most. Only about what is shown here: it changes nothing for the others.</summary>
        public bool Leaderboard { get { return board; } set { board = value; set("Leaderboard", value ? "1" : "0"); } }

        /// <summary>The cats that are visiting.</summary>
        public List<Friend> Visiting(DateTime utc) { return visitors && On ? Friends.Where(f => Busy(f, utc)).OrderBy(f => f.Together ? 0 : 1).Take(4).ToList() : new List<Friend>(); }
        public static bool Busy(Friend f, DateTime utc) { return f.Studying && utc < f.Started.AddMinutes(f.Length == 0 ? FocusTimer.Longest : f.Length); }

        /// <returns>True when it is on its way.</returns>
        /// <param name="find">One of your finds, instead of a treat.</param>
        public bool Give(string to, bool nudge, int find = -1)
        {
            if (find >= 0 && (nudge || find >= Finds)) return false;
            var f = Friends.FirstOrDefault(p => p.Login == to);
            if (f == null || !(nudge ? f.MayNudge : f.MayTreat)) return false;
            if (nudge) f.MayNudge = false; else f.MayTreat = false;
            gifts.Add(Journal.NewId() + "," + to + "," + (nudge ? "1" : find < 0 ? "0" : (find + 2).ToString(CultureInfo.InvariantCulture)));
            next = 0;
            return true;
        }

        /// <summary>Which find this is, or -1. The last word of a gift is 0 for a treat, 1 for a nudge, and from 2 on for the finds.</summary>
        static int FindIn(string gift) { return Records.Number(gift.Split(',')[2], out long what) && what > 1 && what < 2 + Collection.Finds.Length ? (int)what - 2 : -1; }
        /// <summary>How many of these are on their way.</summary>
        public int Sending(int find) { return gifts.Count(g => FindIn(g) == find); }
        /// <summary>What became of the finds you gave. Taken out by who looked at it.</summary>
        public readonly List<Parcel> Parcels = new List<Parcel>();
        void Settled(string gift, bool arrived) { var p = gift.Split(','); Parcels.Add(new Parcel { Id = p[0], Login = p[1], Find = FindIn(gift), Arrived = arrived }); }

        /// <summary>It has reached you, so the server can forget it.</summary>
        public void Accept(Gift gift) { Gifts.Remove(gift); got.Add(gift.Id); next = Math.Min(next, 2); }

        /// <summary>This PC was off for a while. Find out first what the others did meanwhile.</summary>
        /// <returns>True as long as it may still hear.</returns>
        public bool Wait()
        {
            if (!On || tooOld) return false;
            if (waiting < 0) { waiting = Patience; next = 0; asking = null; }
            return waiting > 0;
        }
        /// <summary>There is nothing to wait for any more.</summary>
        public void Waited() { waiting = -1; }

        public static string Clean(string escaped, int longest)
        {
            string s = new string(Uri.UnescapeDataString(escaped).Where(ch => ch >= ' ').ToArray()).Trim();
            return Study.Clip(s, longest);
        }

        /// <param name="mine">Your timer as this PC knows it, or null.</param>
        /// <param name="away">Nobody is at this PC.</param>
        /// <returns>Something to say, or null.</returns>
        public string Tick(double dt, DateTime now, TimerState mine, bool away, Rounds plan = null)
        {
            if (waiting > 0) waiting = Math.Max(0, waiting - dt);
            if (link != sync.Link)
            {
                link = sync.Link; asking = null; next = 1; Open = tooOld = false; Trouble = null; Me = ""; Friends = new List<Friend>(); Gifts.Clear(); gifts.Clear(); got.Clear(); sentCard = "";
                ask.Clear(); Parties = new List<Party>(); Newer = false; Goal = GoalMinutes = 0; Reached = null; hats = HatsBefore; Finds = 0; Parcels.Clear();
            }
            if (!On) return null;
            next -= dt;
            // Gifts wait at the server until you are here: you may be at another PC, and get them there.
            bool slept = (now - ticked).Duration() > TimeSpan.FromMinutes(1); ticked = now;
            if (away || slept) { foreach (var g in Gifts) had.Remove(g.Id); Gifts.Clear(); } else if (wasAway) next = Math.Min(next, .5);
            wasAway = away || slept;
            stale |= away || slept;                  // what was asked before you came back may have reached you elsewhere since
            if (asking != null)
            {
                if (!asking.IsCompleted) return null;
                var a = asking.Status == TaskStatus.RanToCompletion ? asking.Result : new Answer { Problem = "something went wrong" };
                asking = null;
                if (a.Problem != null)
                {
                    bool old = a.Problem == NothingThere;
                    hats = HatsBefore; Finds = 0;
                    next = old ? 600 : waiting > 0 ? 5 : Seldom;
                    Trouble = old ? "Your server is from before there were friends. Whoever looks after it can update it." : "I can't reach the server right now: " + a.Problem + ".";
                    tooOld = old;
                    if (old) { Open = false; waiting = -1; }
                    return null;
                }
                foreach (string id in a.Got) got.Remove(id);
                foreach (string g in a.Gifts) gifts.Remove(g);
                foreach (string l in a.Asked) ask.Remove(l);
                Read(a.Lines, stale);
                foreach (string g in a.Gifts.Where(g => FindIn(g) >= 0)) Settled(g, a.Lines.Contains("gave=" + g.Split(',')[0]));
                foreach (string g in gifts.Where(g => FindIn(g) >= Finds).ToList()) { gifts.Remove(g); Settled(g, false); }
                Open = true; Trouble = null; tooOld = false;
                next = got.Count + gifts.Count + ask.Count > 0 || stale && !away ? 0 : Watched ? Watching : away && (mine == null || mine.Ended) ? Seldom : Often;
                if (Friends.Count == 0 || get("RoomTold") == "1") return null;
                set("RoomTold", "1");
                return "You share your server with " + Names(Friends) + ". You can now see each other's cat, subject and study time, but never what you typed as a goal. Look under Friends.";
            }
            string card = Fitting(Card()), timer = mine == null ? "" : mine.Text(false) + plan;
            if (card != sentCard || timer != sentTimer) next = Math.Min(next, 1);
            if (Watched) next = Math.Min(next, Watching);
            if (next > 0) return null;
            stale = away;
            next = Often; sentCard = card; sentTimer = timer;
            var letter = new StringBuilder(Hello).Append(' ').Append(Records.Day(Study.DayOf(now))).Append("\ncard=").Append(card).Append('\n');
            if (mine != null) letter.Append("timer=").Append(mine).Append('\n');
            if (mine != null && plan != null && plan.Id == mine.Id) letter.Append("rounds=").Append(plan).Append('\n');
            var asked = ask.Take(10).ToList();
            foreach (string l in asked) letter.Append(l).Append('\n');
            var told = got.Take(50).ToList(); var given = gifts.Where(g => FindIn(g) < Finds).Take(20).ToList();
            foreach (string id in told) letter.Append("got=").Append(id).Append('\n');
            foreach (string g in given) letter.Append("give=").Append(g).Append('\n');
            var bytes = Encoding.ASCII.GetBytes(letter.ToString());
            string to = sync.Address + "/v1/room", key = sync.Key;
            asking = Task.Run(() =>
            {
                try
                {
                    var lines = Encoding.ASCII.GetString(post(to, key, bytes)).Split('\n');
                    return lines[0] == Hello ? new Answer { Lines = lines, Got = told, Gifts = given, Asked = asked } : new Answer { Problem = "there is something else at that address" };
                }
                catch (IOException e) { return new Answer { Problem = e.Message }; }
            });
            return null;
        }

        /// <summary>The card, bareheaded when the server doesn't know the hat.</summary>
        string Fitting(string card)
        {
            int at = card.LastIndexOf(',') + 1;
            return Records.Number(card.Substring(at), out long hat) && hat > hats ? card.Substring(0, at) + "0" : card;
        }

        static string Names(List<Friend> all)
        {
            var n = all.Select(f => f.Name).ToList();
            return n.Count == 1 ? n[0] : n.Count > 4 ? n.Count + " others" : string.Join(", ", n.Take(n.Count - 1)) + " and " + n.Last();
        }

        void Read(string[] lines, bool away)
        {
            var there = new HashSet<string>();
            var friends = new List<Friend>();
            var parties = new List<Party>(); bool newer = false; int goal = 0, reachedMinutes = 0;
            Plan = null; hats = HatsBefore; Finds = 0;
            foreach (string line in lines.Skip(1))
            {
                int eq = line.IndexOf('=');
                if (eq < 1) continue;
                string value = line.Substring(eq + 1);
                switch (line.Substring(0, eq))
                {
                    case "me": Me = value; break;
                    case "timer": Timer = TimerState.Read(value); break;
                    case "rounds": Plan = Rounds.Read(value); break;
                    case "hats": if (Records.Number(value, out long last)) hats = (int)Math.Min(last, LastHat); break;
                    case "finds": if (Records.Number(value, out long many)) Finds = (int)Math.Min(many, Collection.Finds.Length); break;
                    case "level": newer = value == Records.Level; break;
                    case "together": var party = Party.Read(value); if (party != null && parties.Count < 20) parties.Add(party); break;
                    case "goal":
                        var w = value.Split(',');
                        if (w.Length != 3 || !Records.Number(w[0], out long hours) || !Records.Number(w[1], out long minutes) || hours > 1000 || minutes > 1000000) break;
                        goal = (int)hours; reachedMinutes = (int)minutes;
                        if (Records.Day(w[2], out _)) Reached = w[2];
                        break;
                    case "friend": var f = Friend.Read(value); if (f != null && friends.Count < 200) friends.Add(f); break;
                    case "gift":
                        var p = value.Split(',');
                        there.Add(p[0]);
                        if (p.Length == 3 && p[1] != "" && !away && had.Add(p[0])) Gifts.Add(new Gift { Id = p[0], Login = p[1], From = new Friend { Login = p[1] }.Name, Nudge = p[2] == "1", Find = FindIn(value) });
                        break;
                }
            }
            foreach (string g in gifts)                     // clicked while this was on its way
            {
                var p = g.Split(',');
                var f = friends.FirstOrDefault(x => x.Login == p[1]);
                if (f != null) { if (p[2] == "1") f.MayNudge = false; else f.MayTreat = false; }
            }
            Gifts.RemoveAll(g => !there.Contains(g.Id));              // another PC was first
            Friends = friends;
            Newer = newer; Parties = parties; GoalMinutes = reachedMinutes;
            if (!ask.Any(l => l.StartsWith("goal=", StringComparison.Ordinal))) Goal = goal;
            foreach (var f in friends) f.Together = parties.Any(p => p.Who.Contains(Me) && p.Who.Contains(f.Login));
            waiting = waiting > 0 ? 0 : waiting;
        }
    }
}
