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
        public static readonly string[] Switches = { "SecondCat", "Bed", "Box", "StayOnTaskbar", "Pounce", "Paws", "Visitors", "Sounds", "BreakReminder", "AutoUpdate", "StartUp", "Calm", "Shown" };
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
            + " if (!main.isConnected || !document.fonts.check('16px Nunito')) throw 'lettering'; if (!pics.sit || things.finds.length !== 12) throw 'pictures'; kitty.show('timer');"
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
                case "todone": mind.Study.EndTodo(a, true); break;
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
                case "cat": if (n >= 0 && n < CatArt.Cats.Length) home.Cat = n; break;
                case "cat2": if (n >= 0 && n < CatArt.Cats.Length) home.SecondLook = n; break;
                case "treat": mind.Room.Give(a, false); break;
                case "nudge": mind.Room.Give(a, true); break;
                case "view": mind.Room.Watched = a == "friends"; break;
                case "hat": if (n >= 0 && n < mind.Hats.Length) home.Hat = n; break;
                case "hat2": if (n >= 0 && n < mind.Hats.Length) home.SecondHat = n; break;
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
                    if (a == "Paws") mind.Paws = p[2] == "1"; else if (a == "Visitors") mind.Room.Visitors = p[2] == "1"; else if (a == "Shown") mind.Shown = p[2] == "1"; else home[a] = p[2] == "1";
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

        static int Int(string s) { return int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : -1; }

        /// <summary>What the page should run to be up to date. Call it often: mostly there is nothing.</summary>
        public List<string> News(DateTime now)
        {
            var news = new List<string>();
            if (!ready) return news;
            Hat hat = home.Hat == 0 ? Season.HatFor(now, home.Born) : (Hat)(home.Hat - 1);
            Hat hat2 = home.SecondHat == 0 ? Season.HatFor(now, home.Born) : (Hat)(home.SecondHat - 1);
            bool two = home["SecondCat"];
            string looksNow = home.Cat + "," + (two ? home.SecondLook + "," + (int)hat2 : "") + "," + CatArt.Cats.Length + "," + (int)hat + "," + (int)mind.Weather.Wear;
            if (looksNow != looks)
            {
                bool first = looks == null;
                looks = looksNow;
                news.Add("pictures(" + Json(Set("sit", Picture(art.Render(Pose.Sit, 1, false, hat, 6, home.Cat, mind.Weather.Wear), 6), "sit2", two ? Picture(art.Render(Pose.Sit, 1, false, hat2, 6, home.SecondLook, mind.Weather.Wear), 6) : "", "nest", Picture(art.Render(Pose.Nest, 9.5, false, hat, 6, home.Cat), 6))) + ")");
                if (first) news.Add("things(" + Json(Set("fish", Picture(art.Render(Thing.Fish, 0, 8), 8), "crown", Picture(art.Render(Thing.Crown, 0, 8), 8), "finds", Collection.Finds.Select((f, i) => Picture(art.Render(Thing.Gift, i, 8), 8)))) + ")");
            }
            if (journal != mind.Journal.Version)
            {
                journal = mind.Journal.Version;
                news.Add("sessions(" + Json(mind.Study.Sessions.Select(s => new object[] { Records.Day(s.Day), s.Subject, s.Minutes, s.Goal, (int)s.Outcome, s.Utc.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture), s.Id })) + ")");
            }
            foreach (var f in mind.Room.Friends)
                foreach (bool asleep in new[] { false, true })
                    if ((asleep == Room.Busy(f, now.ToUniversalTime())) && faces.Add(Face(f, asleep)))
                        news.Add("face(" + Json(Face(f, asleep)) + "," + Json(Picture(asleep ? art.Render(f, 0, 0, 3) : art.Render(Pose.Sit, 1, false, (Hat)f.Hat, 3, CatArt.Look(f.Look)), 3)) + ")");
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
            return Set("newer", room.Newer, "goal", room.Goal, "minutes", room.GoalMinutes,
                "parties", room.Parties.Where(p => p.End > utc).Select(p => Set("id", p.Id, "from", p.From == room.Me ? "" : new Friend { Login = p.From }.Name, "start", Since1970(p.Start), "minutes", p.Minutes, "who", p.Who.Where(w => w != room.Me).Select(w => new Friend { Login = w }.Name), "in", p.Who.Contains(room.Me))),
                "trouble", room.Trouble, "open", room.Open, "me", new Friend { Login = room.Me }.Name, "friends", room.Friends.Select(f =>
            {
                bool busy = Room.Busy(f, utc);
                return Set("login", f.Login, "name", f.Name, "cat", f.Cat, "face", Face(f, busy), "studying", busy, "started", Since1970(f.Started), "length", f.Length, "subject", f.Subject, "today", f.Today, "week", f.Week, "together", f.Together, "treat", f.MayTreat, "nudge", f.MayNudge && !busy);
            }));
        }

        object State(DateTime now)
        {
            var f = mind.Focus;
            var last = mind.Last;
            return Set(
                "system", home.System, "version", typeof(Panel).Assembly.GetName().Version.ToString(3), "update", Release.State, "today", Records.Day(Study.DayOf(now)), "newDay", Study.NewDay,
                "running", f.Running, "started", Since1970(f.Started), "length", f.Length, "longest", FocusTimer.Longest, "goal", f.Goal, "subject", f.Subject,
                "rest", f.OnBreak ? Since1970(f.RestEnds) : 0,
                "last", last == null ? null : Set("minutes", last.Minutes, "fish", last.Fish, "find", last.Find, "goal", last.Goal, "subject", last.Subject, "until", last.Until, "left", last.Until > 0 ? Since1970(last.Left) : 0),
                "plan", f.Plan == null || f.Plan.Over ? null : Set("round", f.Plan.Round, "of", f.Plan.Of, "rest", f.Plan.More ? f.Plan.Break : f.Plan.Last, "more", f.Plan.More), "rounds", mind.UsualRounds,
                "todos", mind.Study.Todos.Select(t => new[] { t.Id, t.Subject, t.Text }), "exams", mind.Study.Exams.OrderBy(x => x.Value).Select(x => new[] { x.Key, Records.Day(x.Value) }),
                "noises", Ambience.Kinds, "noise", mind.Noise, "loud", mind.Loudness,
                "question", mind.Question, "answers", mind.Question == null ? new string[0] : mind.Answers,
                "subjects", mind.Study.Subjects, "target", mind.Study.Target, "days", mind.Study.DaysThisWeek(Study.DayOf(now)),
                "fish", mind.Study.Fish, "counts", mind.Collection.Counts, "names", Collection.Finds.Select((n, i) => Collection.Line(i, 1)), "diary", mind.Diary.Lines(now, home.Born),
                "cats", CatArt.Cats, "cat", home.Cat, "cat2", home.SecondLook, "hats", mind.Hats, "hat", home.Hat, "hat2", home.SecondHat, "keys", home.Keys?.Title(home.System == "Mac") ?? "", "size", home.Size, "sizes", new[] { CatArt.Smallest, CatArt.Normal, CatArt.Largest }, "name", home.Name, "name2", home.SecondName, "female", mind.Female, "female2", mind.SecondFemale,
                "on", Switches.Where(s => s == "Paws" ? mind.Paws : s == "Visitors" ? mind.Room.Visitors : s == "Shown" ? mind.Shown : home[s]),
                "quiet", new object[] { (int)mind.Quiet.Mode, mind.Quiet.From, mind.Quiet.Until, mind.Quiet.Weekdays },
                "room", Friends(now.ToUniversalTime()), "place", mind.Weather.Place, "server", mind.Sync.Address, "sync", mind.Sync.Address == "" ? "" : mind.Sync.Status);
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

        // ---- pictures ----

        /// <summary>Cuts the empty edges off one of her pictures.</summary>
        static string Picture(uint[] px, int scale)
        {
            int w = CatArt.W * scale, h = px.Length / w, x0 = w, x1 = 0, y0 = h, y1 = 0;
            for (int i = 0; i < px.Length; i++)
                if (px[i] >> 24 > 8) { int x = i % w, y = i / w; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
            if (x1 < x0) return "";
            int wide = x1 - x0 + 1, high = y1 - y0 + 1;
            var cut = new uint[wide * high];
            for (int y = 0; y < high; y++) Array.Copy(px, (y + y0) * w + x0, cut, y * wide, wide);
            return "data:image/png;base64," + Convert.ToBase64String(Png(cut, wide, high));
        }

        internal static byte[] Png(uint[] argb, int w, int h)
        {
            var raw = new byte[h * (w * 4 + 1)];
            for (int y = 0, o = 0; y < h; y++)
            {
                o++;                                                    // no filter
                for (int x = 0; x < w; x++) { uint c = argb[y * w + x]; raw[o++] = (byte)(c >> 16); raw[o++] = (byte)(c >> 8); raw[o++] = (byte)c; raw[o++] = (byte)(c >> 24); }
            }
            uint a = 1, b = 0;
            foreach (byte v in raw) { a = (a + v) % 65521; b = (b + a) % 65521; }
            var data = new MemoryStream();
            data.WriteByte(0x78); data.WriteByte(0x9C);
            using (var z = new DeflateStream(data, CompressionMode.Compress, true)) z.Write(raw, 0, raw.Length);
            data.Write(Big(b << 16 | a), 0, 4);

            var png = new MemoryStream();
            png.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
            Chunk(png, "IHDR", Big((uint)w).Concat(Big((uint)h)).Concat(new byte[] { 8, 6, 0, 0, 0 }).ToArray());
            Chunk(png, "IDAT", data.ToArray());
            Chunk(png, "IEND", new byte[0]);
            return png.ToArray();
        }

        static byte[] Big(uint n) { return new[] { (byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n }; }

        static void Chunk(Stream to, string type, byte[] data)
        {
            var body = Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
            uint crc = 0xFFFFFFFF;
            foreach (byte v in body) { crc ^= v; for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? crc >> 1 ^ 0xEDB88320 : crc >> 1; }
            to.Write(Big((uint)data.Length), 0, 4); to.Write(body, 0, body.Length); to.Write(Big(~crc), 0, 4);
        }
    }
}
