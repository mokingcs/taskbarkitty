using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace TaskbarKitty
{
    /// <summary>What her window needs from the PC she lives on.</summary>
    interface IHome
    {
        /// <summary>"Windows" or "Mac".</summary>
        string System { get; }
        int Cat { get; set; }
        int SecondLook { get; set; }
        int Hat { get; set; }
        /// <summary>The second cat's, which is the same as the first one's until you choose.</summary>
        int SecondHat { get; set; }
        /// <summary>From CatArt.Smallest to CatArt.Largest.</summary>
        int Size { get; set; }
        string Name { get; set; }
        string SecondName { get; set; }
        DateTime Born { get; }
        /// <summary>One of the <see cref="Panel.Switches"/>.</summary>
        bool this[string name] { get; set; }
        void LookForCats();
        void OpenCatsFolder();
        /// <summary>Looks for a new version right away, also when she doesn't do so by herself.</summary>
        void CheckForUpdate();
        void Feed();
        void Show(int find);
        /// <summary>One of the <see cref="Panel.Games"/>.</summary>
        void Play(string game);
        /// <summary>Numbers are written with a comma here, as in most of Europe.</summary>
        bool DecimalComma { get; }
        /// <summary>Asks where, and saves it there.</summary>
        void Save(string name, string text);
        /// <summary>Asks where, and saves the picture there.</summary>
        void SavePicture(string name, byte[] png);
        /// <returns>False when another program keeps the clipboard to itself.</returns>
        bool CopyPicture(byte[] png);
        /// <summary>What starts and stops the timer from any program, or null. Setting it can fail: then it is still what it was.</summary>
        Shortcut Keys { get; }
        /// <returns>What went wrong, or null.</returns>
        string UseKeys(Shortcut keys);
    }

    /// <summary>
    /// The window with everything in it. What it looks like is in app/index.html, the same page on Windows and on the Mac; this is what the page knows and can do.
    /// The page sends lines of text, a word and then what goes with it. It gets calls to its own functions back.
    /// </summary>
    sealed class Panel
    {
        public static readonly string[] Switches = { "SecondCat", "Bed", "Box", "StayOnTaskbar", "Pounce", "Paws", "Visitors", "Sounds", "BreakReminder", "AutoUpdate", "StartUp", "Calm", "Shown", "Care", "Leaderboard" };
        public static readonly string[] Games = { "pet", "treat", "yarn", "mouse", "walk", "meow", "nap" };

        readonly Companion mind;
        readonly IHome home;
        readonly CatArt art = new CatArt();
        readonly List<string> calls = new List<string>();
        bool ready;
        /// <summary>The page is there, and has been told everything.</summary>
        public bool Ready { get { return ready && state != null; } }
        string state, looks;
        int journal;
        readonly HashSet<string> faces = new HashSet<string>();

        // ---- for the tests: visits every part of the real page, types a subject, and starts it ----

        /// <summary>What the page answered.</summary>
        public string Said { get; private set; }
        public const string Visit = "(async () => { try { await document.fonts.load('16px Nunito'); for (const v of Object.keys(VIEWS)) { kitty.show(v); if (!main.querySelector('h1, .big') || nav.querySelector('[aria-current]').textContent !== VIEWS[v]) throw v; }"
            + " if (!main.isConnected || !document.fonts.check('16px Nunito')) throw 'lettering'; if (!pics.sit || things.finds.length !== S.names.length) throw 'pictures'; kitty.show('timer');"
            + " const box = document.getElementById('subject'); box.value = 'Maths <b>'; box.dispatchEvent(new Event('input')); [...document.querySelectorAll('button')].find((b) => b.textContent === 'Add').click();"
            + " send('test', 'visited'); } catch (e) { send('test', 'failed at ' + e); } })(); 0";
        public const string Begin = "try { document.querySelector('[aria-label=\"Start Maths <b>\"]').click(); send('test', 'began'); } catch (e) { send('test', 'failed at ' + e); }";

        public Panel(Companion mind, IHome home) { this.mind = mind; this.home = home; }

        /// <summary>The page, with its lettering inside: it never asks the internet for anything.</summary>
        public static string Page()
        {
            using (var html = new StreamReader(Open("app.html"), Encoding.UTF8))
            using (var font = new MemoryStream())
            {
                using (var from = Open("nunito.woff2")) from.CopyTo(font);
                return html.ReadToEnd().Replace("NUNITO", Convert.ToBase64String(font.ToArray()));
            }
        }

        static Stream Open(string name) { return typeof(Panel).Assembly.GetManifestResourceStream(name); }

        /// <summary>The page is loaded anew, and knows nothing yet.</summary>
        public void Forget() { ready = false; calls.Clear(); faces.Clear(); }

        /// <summary>The window opens again, and the page is still where it was.</summary>
        public void Refresh() { if (ready) calls.Add("show(view)"); }

        /// <summary>Opens one part of the page, now or as soon as it is there.</summary>
        public void Show(string view) { calls.Add("show(" + Json(view) + ")"); }

        /// <summary>Does what was clicked. Anything it doesn't understand it leaves alone.</summary>
        public void Got(string message, DateTime utc)
        {
            var p = message.Split('\n');
            string a = p.Length > 1 ? p[1].Trim() : "";
            int n = int.TryParse(a, NumberStyles.None, CultureInfo.InvariantCulture, out int number) ? number : -1;
            switch (p[0])
            {
                case "ready": ready = true; state = looks = null; faces.Clear(); journal = -1; home.LookForCats(); break;
                case "start":
                    if (p.Length == 4 && n >= 0 && n <= FocusTimer.Longest) mind.StartFocus(n, p[3].Trim(), utc, mind.Study.AddSubject(p[2]) ?? "");
                    break;
                case "stop": mind.StopFocus(utc); break;
                case "answer": if (mind.Question != null && n < mind.Answers.Length) mind.Answer(n, utc); break;
                case "done": mind.Last = null; break;
                case "endbreak": mind.EndBreak(utc); break;
                case "rounds":
                    var rounds = p.Length == 7 ? Rounds.Make(n, Int(p[2]), Int(p[3]), Int(p[4])) : null;
                    if (rounds != null) mind.StartRounds(rounds, p[6].Trim(), utc, mind.Study.AddSubject(p[5]) ?? "");
                    break;
                case "stoprounds": mind.StopRounds(); break;
                case "until": mind.StoppedThen(); break;
                case "correct": if (p.Length == 4) mind.Study.Correct(a, Int(p[2]), mind.Study.AddSubject(p[3]) ?? ""); break;
                case "remove": if (p.Length == 3) mind.Study.Remove(a, p[2] == "1"); break;
                case "log":
                    if (p.Length != 5 || Int(p[3]) < Study.Shortest || Int(p[3]) > FocusTimer.Longest || !DateTime.TryParseExact(a + " " + p[2], "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var from1)) break;
                    var day = from1.Date;
                    if (from1.Hour < Study.NewDay) from1 = from1.AddDays(1);            // the night after it
                    if (day.Year < 2000 || from1.AddMinutes(Int(p[3])).ToUniversalTime() > utc) { calls.Add("say(" + Json("That is still to come. Pick an earlier time.") + ")"); break; }
                    mind.Study.Log(Int(p[3]), "", from1.ToUniversalTime(), day, mind.Study.AddSubject(p[4]) ?? "");
                    break;
                case "todo": if (p.Length == 3) mind.Study.AddTodo(mind.Study.AddSubject(a) ?? "", p[2]); break;
                case "todone": mind.Finish(a); break;
                case "todrop": mind.Study.EndTodo(a, false); break;
                case "exam": if (p.Length == 3 && a != "" && (p[2] == "" || Records.Day(p[2], out _))) mind.Study.SetExam(a, Records.Day(p[2], out var when) ? when : (DateTime?)null); break;
                case "together": if (p.Length == 3) mind.StudyTogether(n, mind.Study.AddSubject(p[2]) ?? ""); break;
                case "join":
                    string not = p.Length == 3 ? mind.JoinParty(a, mind.Study.AddSubject(p[2]) ?? "", utc) : null;
                    if (not != null) calls.Add("say(" + Json(not) + ")");
                    break;
                case "goal": if (n >= 0 && n <= 1000) mind.Room.SetGoal(n); break;
                case "noise": if (n >= 0 && n < Ambience.Kinds.Length) { mind.Noise = n; mind.TryNoise(); } break;
                case "loud": if (n >= 0 && n <= 100) { mind.Loudness = n; mind.TryNoise(); } break;
                case "subject": mind.Study.AddSubject(a); break;
                case "forget": mind.Study.RemoveSubject(p.Length > 1 ? p[1] : ""); break;
                case "target": if (n == 0 || n >= 2 && n <= 7) mind.Study.Target = n; break;
                case "feed": if (mind.Study.Fish > 0) home.Feed(); break;
                case "find": if (n >= 0 && n < Collection.Finds.Length && mind.Collection.Counts[n] > 0) home.Show(n); break;
                case "swap":
                    var became = mind.Collection.Swap(Study.DayOf(utc.ToLocalTime()));
                    if (became >= 0) home.Show(became.Value);
                    if (became != null) calls.Add("say(" + Json(became < 0 ? "That is a golden fish more." : "Look what I got for it: " + Collection.Finds[became.Value] + "!") + ")");
                    break;
                case "buy":
                    if (n < 0 || n >= Shop.Items.Length || !mind.Shop.Buy(Shop.Items[n])) break;
                    Use(Shop.Items[n]); mind.Cheer();
                    break;
                case "use": if (n >= 0 && n < Shop.Items.Length && mind.Shop.Has(Shop.Items[n])) Use(Shop.Items[n]); break;
                case "cat": if (n >= 0 && n < CatArt.Cats.Length) home.Cat = n; break;
                case "cat2": if (n >= 0 && n < CatArt.Cats.Length) home.SecondLook = n; break;
                case "treat": mind.Give(a, false); break;
                case "nudge": mind.Give(a, true); break;
                case "gift":
                    string given = p.Length == 3 ? mind.GiveFind(a, Int(p[2])) : null;
                    if (given != null) calls.Add("say(" + Json(given) + ")");
                    break;
                case "postcard":
                    var png = p.Length == 3 ? PictureIn(p[2]) : null;
                    if (png == null) break;
                    if (a == "save") home.SavePicture("Study postcard.png", png);
                    else if (a == "copy") calls.Add("say(" + Json(home.CopyPicture(png) ? "Copied. You can paste it in a chat now." : "I couldn't copy that. Try again, or save it.") + ")");
                    break;
                case "welcomed": mind.Welcomed(); break;
                case "view": mind.Room.Watched = a == "friends" || a == "bond"; break;
                case "hat": if (n >= 0 && n < mind.Hats.Length && mind.Hats[n] != null) home.Hat = n; break;
                case "hat2": if (n >= 0 && n < mind.Hats.Length && mind.Hats[n] != null) home.SecondHat = n; break;
                case "play": if (Games.Contains(a)) home.Play(a); break;
                case "csv": home.Save("Study time.csv", mind.Study.Csv(home.DecimalComma ? ';' : ',')); break;
                case "shortcut":
                    bool mac = home.System == "Mac";
                    var keys = p.Length == 4 ? Shortcut.Read(a + "," + p[2] + "," + p[3], mac) : null;
                    string no = keys == null && a != "" ? "Those keys can't be used. Hold two of " + (mac ? "Control, Option, Shift and Command" : "Ctrl, Alt and Shift") + ", and press a letter or a number." : home.UseKeys(keys);
                    if (no != null) calls.Add("say(" + Json(no) + ")");
                    break;
                case "size": if (n >= CatArt.Smallest && n <= CatArt.Largest) home.Size = n; break;
                case "name": home.Name = Study.Clip(a, 20); break;
                case "name2": home.SecondName = Study.Clip(a, 20); break;
                case "female": mind.Female = n == 1; break;
                case "female2": mind.SecondFemale = n == 1; break;
                case "test": Said = a; break;
                case "folder": home.OpenCatsFolder(); break;
                case "update": home.CheckForUpdate(); break;
                case "switch":
                    if (p.Length != 3 || !Switches.Contains(a)) break;
                    if (a == "Paws") mind.Paws = p[2] == "1"; else if (a == "Visitors") mind.Room.Visitors = p[2] == "1"; else if (a == "Shown") mind.Shown = p[2] == "1"; else if (a == "Leaderboard") mind.Room.Leaderboard = p[2] == "1"; else if (a == "Care") mind.Care.On = p[2] == "1"; else home[a] = p[2] == "1";
                    break;
                case "quiet":
                    if (n >= 0 && n <= 2 && p.Length == 5 && int.TryParse(p[2], out int from) && int.TryParse(p[3], out int until) && from >= 0 && from < 24 && until >= 0 && until < 24)
                    { mind.Quiet.Mode = (QuietTimes.Kind)n; mind.Quiet.From = from; mind.Quiet.Until = until; mind.Quiet.Weekdays = p[4] == "1"; }
                    break;
                case "weather": if (a != mind.Weather.Place) mind.Weather.Set(Study.Clip(a, 60)); break;
                case "server":
                    if (a == mind.Sync.Address) break;
                    string wrong = mind.Sync.Use(a);
                    if (wrong != null) calls.Add("say(" + Json(wrong) + ")");
                    break;
            }
        }

        const int LargestPicture = 16 << 20;

        /// <returns>The PNG that the page drew, or null when it is none.</returns>
        static byte[] PictureIn(string base64)
        {
            if (base64.Length > LargestPicture) return null;
            byte[] png;
            try { png = Convert.FromBase64String(base64); }
            catch (FormatException) { return null; }
            return png.Length > 8 && png[0] == 0x89 && png[1] == 'P' && png[2] == 'N' && png[3] == 'G' ? png : null;
        }

        void Use(Shop.Item item) { if (item.Kind == Shop.Kind.Hat) home.Hat = item.Look + 1; else mind.Shop.Use(item); }

        static int Int(string s) { return int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : -1; }

        /// <summary>What the page should run to be up to date. Call it often: mostly there is nothing.</summary>
        public List<string> News(DateTime now)
        {
            var news = new List<string>();
            if (!ready) return news;
            Hat hat = home.Hat == 0 ? Season.HatFor(now, home.Born) : (Hat)(home.Hat - 1);
            Hat hat2 = home.SecondHat == 0 ? Season.HatFor(now, home.Born) : (Hat)(home.SecondHat - 1);
            bool two = home["SecondCat"];
            mind.Shop.Lay();
            string looksNow = home.Cat + "," + (two ? home.SecondLook + "," + (int)hat2 : "") + "," + CatArt.Cats.Length + "," + (int)hat + "," + (int)mind.Weather.Wear + "," + CatArt.Cushion;
            if (looksNow != looks)
            {
                bool first = looks == null;
                looks = looksNow;
                news.Add("pictures(" + Json(Set("sit", Picture.Url(art.Render(Pose.Sit, 1, false, hat, 6, home.Cat, mind.Weather.Wear), 6), "sit2", two ? Picture.Url(art.Render(Pose.Sit, 1, false, hat2, 6, home.SecondLook, mind.Weather.Wear), 6) : "", "nest", Picture.Url(art.Render(Pose.Nest, 9.5, false, hat, 6, home.Cat), 6))) + ")");
                if (first) news.Add("things(" + Json(Set("fish", Picture.Url(art.Render(Thing.Fish, 0, 8), 8), "crown", Picture.Url(art.Render(Thing.Crown, 0, 8), 8), "finds", Collection.Finds.Select((f, i) => Picture.Url(art.Render(Thing.Gift, i, 8), 8)),
                    "shop", Shop.Items.Select(i => Picture.Url(i.Kind == Shop.Kind.Yarn ? art.Render(Thing.Yarn, i.Look * CatArt.Around, 8) : art.Render(i.Kind == Shop.Kind.Cushion ? Thing.Bed : Thing.Hat, i.Look, 8), 8)))) + ")");
            }
            if (journal != mind.Journal.Version)
            {
                journal = mind.Journal.Version;
                news.Add("sessions(" + Json(mind.Study.Sessions.Select(s => new object[] { Records.Day(s.Day), s.Subject, s.Minutes, s.Goal, (int)s.Outcome, s.Utc.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture), s.Id })) + ")");
            }
            foreach (var f in mind.Room.Friends)
                foreach (bool asleep in new[] { false, true })
                    if ((asleep == Room.Busy(f, now.ToUniversalTime())) && faces.Add(Face(f, asleep)))
                        news.Add("face(" + Json(Face(f, asleep)) + "," + Json(Picture.Url(asleep ? art.Render(f, 0, 0, 3) : art.Render(Pose.Sit, 1, false, (Hat)f.Hat, 3, CatArt.Look(f.Look)), 3)) + ")");
            string stateNow = Json(State(now));
            if (stateNow != state) news.Add("state(" + (state = stateNow) + ")");
            news.AddRange(calls);
            calls.Clear();
            return news;
        }

        static string Face(Friend f, bool asleep) { return CatArt.KnownLook(CatArt.Look(f.Look)) + "," + f.Hat + (asleep ? ",asleep" : ""); }

        object Friends(DateTime utc)
        {
            var room = mind.Room;
            if (!room.On) return null;
            return Set("newer", room.Newer, "finds", room.Finds, "goal", room.Goal, "minutes", room.GoalMinutes,
                "parties", room.Parties.Where(p => p.End > utc).Select(p => Set("id", p.Id, "from", p.From == room.Me ? "" : new Friend { Login = p.From }.Name, "start", Since1970(p.Start), "minutes", p.Minutes, "who", p.Who.Where(w => w != room.Me).Select(w => new Friend { Login = w }.Name), "in", p.Who.Contains(room.Me))),
                "trouble", room.Trouble, "open", room.Open, "me", new Friend { Login = room.Me }.Name, "friends", room.Friends.Select(f =>
            {
                bool busy = Room.Busy(f, utc);
                return Set("login", f.Login, "name", f.Name, "cat", f.Cat, "face", Face(f, busy), "studying", busy, "started", Since1970(f.Started), "length", f.Length, "subject", f.Subject, "today", f.Today, "week", f.Week, "together", f.Together, "gave", mind.Buddies.Gave(f.Login), "got", mind.Buddies.Got(f.Login), "with", mind.Buddies.With(f.Login), "bond", mind.Buddies.Bond(f.Login), "points", mind.Buddies.Points(f.Login), "step", mind.Buddies.Step(f.Login), "treat", f.MayTreat, "nudge", f.MayNudge && !busy);
            }));
        }

        /// <summary>How the two of you are getting on, and what she would like.</summary>
        object Bond(DateTime now)
        {
            bool calm = home["Calm"];
            var d = mind.Diary; var j = mind.Journal;
            return Set("name", d.BondName, "level", d.Bond, "points", d.Points, "step", d.Step, "days", Math.Max(0, (int)(now.Date - home.Born.Date).TotalDays), "since", mind.Counted,
                "treats", j.Total("treats"), "fish", j.Total("fed"), "pets", j.Total("pets"), "games", j.Total("games"), "gave", mind.Buddies.GaveAll, "got", mind.Buddies.GotAll,
                "mood", mind.Care.Mood(calm), "needs", Care.Needs.Select((n, i) => new object[] { n, mind.Care.Full[i] }).Where((n, i) => !calm || i != 1),
                "granted", mind.Granted(now), "wishes", mind.Wishes(now, calm).Select(w => new object[] { w.Text, w.Have, w.Of }));
        }

        object State(DateTime now)
        {
            var f = mind.Focus;
            var last = mind.Last;
            return Set(
                "system", home.System, "version", typeof(Panel).Assembly.GetName().Version.ToString(3), "update", Release.State, "today", Records.Day(Study.DayOf(now)), "newDay", Study.NewDay,
                "running", f.Running, "started", Since1970(f.Started), "length", f.Length, "longest", FocusTimer.Longest, "goal", f.Goal, "subject", f.Subject,
                "rest", f.OnBreak ? Since1970(f.RestEnds) : 0,
                "last", last == null ? null : Set("minutes", last.Minutes, "fish", last.Fish, "find", last.Find, "goal", last.Goal, "subject", last.Subject, "until", last.Until, "left", last.Until > 0 ? Since1970(last.Left) : 0, "proud", last.Proud, "reply", last.Reply),
                "plan", f.Plan == null || f.Plan.Over ? null : Set("round", f.Plan.Round, "of", f.Plan.Of, "rest", f.Plan.More ? f.Plan.Break : f.Plan.Last, "more", f.Plan.More), "rounds", mind.UsualRounds,
                "todos", mind.Study.Todos.Select(t => new[] { t.Id, t.Subject, t.Text }), "exams", mind.Study.Exams.OrderBy(x => x.Value).Select(x => new[] { x.Key, Records.Day(x.Value) }),
                "noises", Ambience.Kinds, "noise", mind.Noise, "loud", mind.Loudness,
                "question", mind.Question, "answers", mind.Question == null ? new string[0] : mind.Answers,
                "subjects", mind.Study.Subjects, "target", mind.Study.Target, "days", mind.Study.DaysThisWeek(Study.DayOf(now)),
                "fish", mind.Study.Fish, "counts", mind.Collection.Counts, "names", Collection.Finds.Select((n, i) => Collection.Line(i, 1)), "allYear", Collection.AllYear, "season", Season.Of(Study.DayOf(now)), "seasons", Season.Names, "spares", mind.Collection.Spares, "price", Collection.Price, "missing", mind.Collection.Missing(Study.DayOf(now)).Count,
                "shop", Shop.Items.Select(i => new object[] { i.Name, i.Kind.ToString(), i.Price, mind.Shop.Has(i), i.Kind == Shop.Kind.Hat ? home.Hat == i.Look + 1 : mind.Shop.Uses(i) }), "worked", mind.Study.Worked, "proud", Study.Milestone(Study.Milestones(mind.Study.Worked) + 1), "proudFish", Study.Proud,
                "diary", mind.Diary.Lines(now, home.Born),
                "cats", CatArt.Cats, "cat", home.Cat, "cat2", home.SecondLook, "hats", mind.Hats, "hat", home.Hat, "hat2", home.SecondHat, "keys", home.Keys?.Title(home.System == "Mac") ?? "", "size", home.Size, "sizes", new[] { CatArt.Smallest, CatArt.Normal, CatArt.Largest }, "name", home.Name, "name2", home.SecondName, "female", mind.Female, "female2", mind.SecondFemale,
                "on", Switches.Where(s => s == "Paws" ? mind.Paws : s == "Visitors" ? mind.Room.Visitors : s == "Shown" ? mind.Shown : s == "Leaderboard" ? mind.Room.Leaderboard : s == "Care" ? mind.Care.On : home[s]),
                "quiet", new object[] { (int)mind.Quiet.Mode, mind.Quiet.From, mind.Quiet.Until, mind.Quiet.Weekdays },
                "welcome", mind.New, "bond", Bond(now), "room", Friends(now.ToUniversalTime()), "place", mind.Weather.Place, "server", mind.Sync.Address, "sync", mind.Sync.Address == "" ? "" : mind.Sync.Status);
        }

        static long Since1970(DateTime utc) { return utc == default(DateTime) ? 0 : (long)(utc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds; }

        // ---- the little JSON the page needs ----

        static KeyValuePair<string, object>[] Set(params object[] all)
        {
            var set = new KeyValuePair<string, object>[all.Length / 2];
            for (int i = 0; i < set.Length; i++) set[i] = new KeyValuePair<string, object>((string)all[i * 2], all[i * 2 + 1]);
            return set;
        }

        /// <summary>Text is written in plain letters only, so that no name or goal can ever end the script it is in.</summary>
        internal static string Json(object o)
        {
            if (o == null) return "null";
            if (o is bool b) return b ? "true" : "false";
            if (o is int || o is long) return ((IFormattable)o).ToString(null, CultureInfo.InvariantCulture);
            if (o is KeyValuePair<string, object>[] set) return "{" + string.Join(",", set.Select(p => Json(p.Key) + ":" + Json(p.Value))) + "}";
            if (o is string text)
            {
                var s = new StringBuilder("\"");
                foreach (char ch in text)
                    if (ch < ' ' || ch > '~' || ch == '"' || ch == '\\' || ch == '<' || ch == '&') s.Append("\\u").Append(((int)ch).ToString("x4")); else s.Append(ch);
                return s.Append('"').ToString();
            }
            return "[" + string.Join(",", ((IEnumerable)o).Cast<object>().Select(Json)) + "]";
        }
    }
}
