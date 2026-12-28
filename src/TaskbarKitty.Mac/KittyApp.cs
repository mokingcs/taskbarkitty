using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace TaskbarKitty
{
    /// <summary>One cat on screen: where she is, her picture, and the mouse on her.</summary>
    sealed class Cat
    {
        public readonly CatBrain Brain = new CatBrain(new Random());
        public readonly Mac.Overlay Window = new Mac.Overlay(true);
        public readonly bool Second;
        public string Name;
        Pose heard;
        static readonly Random chance = new Random();
        bool pressed, dragging;
        NSPoint pressedAt, last;
        double throwX, throwY;

        public Cat(bool second)
        {
            Second = second;
            Brain.Did = KittyApp.Mind.Did;
            Name = Settings.Get(second ? "SecondName" : "Name");
            Window.Down = () => { pressed = true; pressedAt = last = Mac.Mouse(); };
            Window.Up = Release;
            Window.Right = () => { if (!dragging) Mac.PopUp(m => KittyApp.FillMenu(m, this)); };
        }

        public bool Dragging { get { return dragging; } }
        public double Middle { get { return Brain.X + CatArt.W * KittyApp.Scale / 2.0; } }

        void Release()
        {
            if (dragging) Brain.Drop(throwX, throwY, KittyApp.Scale); else if (pressed) { Brain.Pet(); KittyApp.Clicked(); }
            pressed = dragging = false;
        }

        public void Drag(double dt, NSPoint mouse)
        {
            if (!pressed) return;
            int scale = KittyApp.Scale;
            if (!dragging)
            {
                if (Math.Abs(mouse.X - pressedAt.X) + Math.Abs(mouse.Y - pressedAt.Y) < 5 * scale) return;
                dragging = true;
                throwX = throwY = 0;
                Brain.PickUp();
            }
            if (dt > 0)
            {
                throwX = throwX * .6 + (mouse.X - last.X) / dt * .4;
                throwY = throwY * .6 + (mouse.Y - last.Y) / dt * .4;
            }
            last = mouse;
            Brain.X = mouse.X - CatArt.W * scale / 2.0;             // held by the scruff
            Brain.Feet = mouse.Y + (CatArt.CatH - 24) * scale;
        }

        /// <summary>Meows and purrs as she starts to, and stops purring when she does.</summary>
        public void Speak(bool allowed)
        {
            if (Brain.Pose == heard) return;
            if (heard == Pose.Happy) Mac.Hush();
            heard = Brain.Pose;
            if (!allowed) return;
            if (heard == Pose.Meow) Mac.Play(Sounds.Meow(chance)); else if (heard == Pose.Happy) Mac.Play(Sounds.Purr(chance));
        }
    }

    /// <summary>The Mac app around the cat. What she does and how she looks is the same code as on Windows.</summary>
    static class KittyApp
    {
        /// <summary>Known before anything else: a test neither reads nor writes what is yours.</summary>
        public static readonly bool Testing = Environment.GetCommandLineArgs().Contains("--selftest");
        static readonly string CatsFolder = Path.Combine(Settings.Folder, "cats");
        static readonly CatArt art = new CatArt();
        static readonly Stopwatch clock = Stopwatch.StartNew();
        static readonly BreakClock breakClock = new BreakClock();
        static readonly Workload work = new Workload();
        static DateTime born, hiddenUntil;
        public static readonly Companion Mind = new Companion(Settings.Get, Settings.Set, Updater.Fetch, Updater.Post, Testing ? null : Path.Combine(Settings.Folder, "journal.txt"));
        static int hat, size, look;
        static bool stay, pounce, sounds, breaks, naming, autoUpdate;
        static double nextUpdateCheck = 30;
        static bool checking, leaving;
        static Task<(string Version, string Problem)> update;

        static readonly List<Cat> cats = new List<Cat>();
        static Yarn toy;
        static Mac.Overlay toyWindow, dot, bed;
        static double laserLeft, bedX, bedY, bedGrip;
        static bool bedOut, bedHeld, lowBattery, box;

        static List<Display> displays;
        static List<Box> windows = new List<Box>();
        static List<NSRect> menuBars = new List<NSRect>();
        static double lastTick, nextLook, nextWindows;

        /// <summary>Points per cat unit. The pictures are drawn sharper than that on a Retina screen.</summary>
        public static int Scale { get { return size + 1; } }
        static bool SentAway { get { return hiddenUntil > DateTime.Now || !Testing && Mind.Quiet.Hides(DateTime.Now); } }

        static void Main(string[] args)
        {
            if (args.Contains("--test-update")) { TestUpdate(); return; }
            if (Testing) steps = SelfTest().GetEnumerator();
            bool updated = Updater.CleanUp();
            var wrong = CatArt.FindCats(CatsFolder);                // before her looks, which are remembered by name
            ReadSettings();
            Mac.Start(Tick, m => FillMenu(m, cats[0]));
            displays = Mac.Displays();

            Invite();
            if (Settings.On("SecondCat")) Invite();
            var at = Settings.Get("Bed").Split(',');
            if (at.Length == 2 && int.TryParse(at[0], out int x) && int.TryParse(at[1], out int y)) PutBed(x, y);
            Mac.ShowIcon();
            if (updated) Say("Updated to " + Current.ToString(3) + ".");
            if (wrong != null) Complain(wrong);
            Mac.Run();
        }

        static void ReadSettings()
        {
            born = Settings.Born;
            hiddenUntil = long.TryParse(Settings.Get("HiddenUntil"), out long t) && t > 0 && t < DateTime.MaxValue.Ticks ? new DateTime(t) : DateTime.MinValue;
            hat = Settings.Number("Hat", 0, 8); size = Settings.Number("Size", 1, 2);
            look = Math.Max(0, Array.IndexOf(CatArt.Cats, Settings.Get("Cat")));
            box = Settings.On("Box");
            stay = Settings.On("StayOnTaskbar"); pounce = Settings.On("Pounce", true); sounds = Settings.On("Sounds"); breaks = Settings.On("BreakReminder"); autoUpdate = Settings.On("AutoUpdate", true);
        }

        static void Invite()
        {
            var cat = new Cat(cats.Count > 0);
            var main = displays[0];
            cat.Brain.X = main.Left + (main.Right - main.Left) * (cat.Second ? .3 : .7);
            cat.Brain.Feet = main.Floor;
            cats.Add(cat);
        }

        static Display On(double x, double y)
        {
            foreach (var d in displays) if (d.Has(x, y)) return d;
            return displays.OrderBy(d => Math.Max(0, Math.Max(d.Left - x, x - d.Right)) + Math.Max(0, Math.Max(d.Top - y, y - d.Bottom))).First();
        }

        static bool FullscreenOn(Display d)
        {
            // A full-screen app has no menu bar above it. Its window starts lower on a Mac with a notch.
            if (menuBars.Any(b => b.X < d.Right && b.X + b.W > d.Left && b.Y < d.Top + 5 && b.Y + b.H > d.Top)) return false;
            return Ledges.Fullscreen(windows, (int)d.Left, (int)d.Top + 45, (int)d.Right, (int)d.Bottom);
        }

        static void Tick()
        {
            double now = clock.Elapsed.TotalSeconds, dt = Math.Min(.1, now - lastTick);     // no giant leap after the Mac wakes up
            lastTick = now;
            if (now >= nextLook)
            {
                nextLook = now + 2;
                displays = Mac.Displays();
                Mac.ProcessorTime(out double free, out double all);
                work.Measure(free, all, 2);
                lowBattery = Mac.LowBattery();
            }
            if (displays.Count == 0) return;                        // the lid is closed
            if (now >= nextWindows) { nextWindows = now + .06; windows = Mac.Windows(out menuBars); }

            if (!Testing) Update(now);

            var mouse = Mac.Mouse();
            double idle = Mac.IdleSeconds();
            var monitors = displays.Select(d => new Monitor { Left = (int)d.Left, Top = (int)d.Ceiling, Right = (int)d.Right, Floor = (int)d.Floor, CatHeight = CatArt.CatH * Scale }).ToList();
            var climbable = stay ? new List<Box>() : windows;
            List<Ledge> ledges = Ledges.Build(monitors, climbable), covered = Ledges.Build(monitors, climbable, true);

            Things(dt, idle, mouse, ledges);
            foreach (var cat in cats) Move(cat, dt, idle, mouse, ledges, covered);
            if (Testing && (!steps.MoveNext())) { Console.WriteLine("self-test passed"); Console.Out.Flush(); Environment.Exit(0); }
        }

        static void Move(Cat cat, double dt, double idle, NSPoint mouse, List<Ledge> ledges, List<Ledge> covered)
        {
            var brain = cat.Brain;
            var friend = cats.FirstOrDefault(c => c != cat);
            cat.Drag(dt, mouse);
            brain.Covered = covered;
            brain.MouseX = pounce && !Testing ? mouse.X : double.NaN; brain.MouseY = mouse.Y;
            brain.Away = !Testing && idle >= BreakClock.Pause;
            brain.Toy = toy;
            brain.LaserX = laserLeft > 0 ? mouse.X : double.NaN;
            brain.BedX = bedOut ? bedX : double.NaN; brain.BedY = bedY;
            brain.Friend = friend?.Brain;
            brain.BedTaken = friend != null && friend.Brain.InBed;
            brain.BedIsBox = box;
            brain.Sleepy = lowBattery || DateTime.Now.Hour < 5;
            brain.Hot = work.Hot;
            brain.Update(dt, ledges, Scale);

            var d = On(cat.Middle, brain.Feet - 1);
            bool hide = SentAway || !cat.Dragging && FullscreenOn(d);
            cat.Speak(sounds && !hide && !Mind.Quiet.Silent(DateTime.Now));
            if (hide) { cat.Window.Hide(); return; }
            Hat wear = hat == 0 ? Season.HatFor(DateTime.Now, born) : (Hat)(hat - 1);
            int sharp = Scale * d.Sharpness;
            Show(cat.Window, art.Render(brain.Pose, brain.Time, brain.FaceLeft, wear, sharp, cat.Second ? (look + 1) % CatArt.Cats.Length : look, Mind.Weather.Wear), sharp, cat.Middle, brain.Feet);
            if (!cat.Dragging) cat.Window.CatchClicks(mouse);
        }

        static void Show(Mac.Overlay on, uint[] px, int sharp, double middle, double bottom)
        {
            double w = CatArt.W * Scale, h = CatArt.H * Scale;
            on.Show(px, CatArt.W * sharp, Math.Round(middle - w / 2), Math.Round(bottom - h), w, h);
        }

        /// <summary>The bed, the toys and the break reminder.</summary>
        static void Things(double dt, double idle, NSPoint mouse, List<Ledge> ledges)
        {
            if (bedOut)
            {
                if (bedHeld) { bedX = mouse.X + bedGrip; bedY = mouse.Y; }
                var d = On(bedX, bedY - 1);
                double half = CatArt.W * Scale / 2.0;
                bedX = Math.Max(d.Left + half, Math.Min(d.Right - half, bedX)); bedY = (int)d.Floor;
                // While she lies in it, the bed is part of her own picture.
                if (SentAway || FullscreenOn(d) || cats.Any(c => c.Brain.InBed)) bed.Hide();
                else { Show(bed, art.Render(box ? Thing.Box : Thing.Bed, 0, Scale * d.Sharpness), Scale * d.Sharpness, bedX, bedY); if (!bedHeld) bed.CatchClicks(mouse); }
            }

            if (toy != null)
            {
                toy.Update(dt, ledges, Scale);
                var d = On(toy.X, toy.Y - 1);
                if (toy.Done) { toy = null; toyWindow.Hide(); }
                else if (SentAway || FullscreenOn(d) || toy.Food && cats.Any(c => c.Brain.Pose == Pose.Eat)) toyWindow.Hide();
                else Show(toyWindow, art.Render(toy, Scale * d.Sharpness, Scale), Scale * d.Sharpness, toy.X, toy.Y);
            }

            if (laserLeft > 0)
            {
                laserLeft -= dt;
                if (Mac.ButtonDown()) laserLeft = 0;
                int sharp = Scale * On(mouse.X, mouse.Y).Sharpness;
                if (laserLeft <= 0) dot.Hide();
                else Show(dot, art.Render(Thing.Laser, 0, sharp), sharp, mouse.X, mouse.Y + (CatArt.CatH - CatArt.LaserY) * Scale);
            }

            string said = Mind.Tick(dt, DateTime.Now, Testing ? 0 : Mac.KeyPresses(), Testing ? 99 : idle, SentAway || !cats[0].Window.Visible, cats[0].Brain, cats.Count > 1 ? cats[1].Brain : null);
            if (said != null) Say(said);
            if (Mind.Present != null && toy == null)
            {
                var p = Mind.Present.Value;
                Mind.Present = null;
                PutDown(p.What, p.Find);
            }
            if (reply && !Mac.MenuOpen) { reply = false; Reply(); }

            if (Mind.Focus.Running || Mind.Focus.OnBreak) breakClock.Reset();             // that already ends with a break
            if (breakClock.Tick(dt, idle) && breaks && !SentAway)
            {
                cats[0].Brain.Meow(6);
                Say("Meow! You've been at it for a while. Time for a short break.");
            }
        }

        static Version Current { get { return typeof(KittyApp).Assembly.GetName().Version; } }

        /// <summary>Looks for a new version soon after she starts and every few hours after that, without holding her up.</summary>
        static void Update(double now)
        {
            if (leaving) return;
            if (checking)
            {
                if (!update.IsCompleted) return;
                if (update.IsCompletedSuccessfully && update.Result.Version != null)
                {
                    if (Mac.MenuOpen || naming || bedHeld || cats.Any(c => c.Dragging)) return;       // not in the middle of something
                    leaving = true;
                    Updater.StartAgain();
                    Mac.Quit();
                    return;
                }
                checking = false;
                string problem = update.IsCompletedSuccessfully ? update.Result.Problem : null;
                if (problem != null && Settings.Get("Told") != problem) { Settings.Set("Told", problem); Say(problem); }       // once is enough
            }
            else if (autoUpdate && now >= nextUpdateCheck)
            {
                checking = true;
                nextUpdateCheck = now + 6 * 60 * 60;
                update = Task.Run(() => (Updater.Run(Current, out string problem), problem));
            }
        }

        /// <summary>Run with --test-update: pretends to be an old version, and really updates and restarts the app it is in.</summary>
        static void TestUpdate()
        {
            string version = Updater.Run(new Version(1, 0, 0, 0), out string problem);
            Console.WriteLine($"updated to {version ?? "nothing"}. {problem}");
            if (version == null) Environment.Exit(1);
            Updater.StartAgain();
        }

        static void Throw(Toss what)
        {
            var at = Mac.Mouse();
            toy = new Yarn(at.X, at.Y - 20 * Scale, what == Toss.Treat || what == Toss.Fish ? 0 : (at.X > cats[0].Brain.X ? 1 : -1) * 90 * Scale, what);
            if (what != Toss.Treat && what != Toss.Fish) Mind.Did(Deed.Played);
            if (toyWindow == null) toyWindow = new Mac.Overlay(false);
        }

        /// <summary>She puts something down next to her: a find, or her yarn when she wants to play.</summary>
        static void PutDown(Toss what, int find)
        {
            var d = On(cats[0].Middle, cats[0].Brain.Feet - 1);
            double middle = cats[0].Middle, side = middle > (d.Left + d.Right) / 2 ? -1 : 1;
            toy = new Yarn(middle + side * 32 * Scale, cats[0].Brain.Feet - 14 * Scale, what == Toss.Yarn ? side * 60 * Scale : 0, what, find);
            if (toyWindow == null) toyWindow = new Mac.Overlay(false);
        }

        static bool reply;

        /// <summary>A click on her also answers what she asked, on the next tick: the question can't open from inside the click.</summary>
        public static void Clicked() { if (Mind.Question != null) reply = true; }

        static void Reply()
        {
            while (Mind.Question != null && !naming)
            {
                naming = true;
                int choice = Mac.Choose(Mind.Question, Mind.Answers);
                naming = false;
                Mind.Answer(choice, DateTime.UtcNow);
                if (choice < 0) return;
            }
        }

        static void StartLaser()
        {
            laserLeft = 30;
            Mind.Did(Deed.Played);
            if (dot == null) dot = new Mac.Overlay(false);
        }

        static void PutBed(double x, double y)
        {
            if (bed == null)
            {
                bed = new Mac.Overlay(true);
                bed.Down = () => { bedHeld = true; bedGrip = bedX - Mac.Mouse().X; };
                bed.Up = () => { bedHeld = false; Settings.Set("Bed", (int)bedX + "," + (int)bedY); };
            }
            bedOut = true; bedX = x; bedY = y;
            Settings.Set("Bed", (int)x + "," + (int)y);
        }

        static void Furnish(bool cardboard, Cat cat)
        {
            bool same = bedOut && box == cardboard;
            box = cardboard; Settings.Set("Box", box);
            if (same) TakeBed(); else if (!bedOut) PutBed(cat.Middle, cat.Brain.Feet);
        }

        static void TakeBed() { bedOut = false; bed.Hide(); Settings.Set("Bed", ""); }

        static void HideUntil(DateTime when)
        {
            hiddenUntil = when; Settings.Set("HiddenUntil", when.Ticks.ToString());
            if (when <= DateTime.Now) Mind.Quiet.Skip(DateTime.Now);        // called back during quiet hours
        }

        static void Say(string text)
        {
            string title = cats[0].Name == "" ? "Taskbar Kitty" : cats[0].Name;
            // The words are passed separately, so nothing in a name is ever run as a script.
            var p = new ProcessStartInfo("/usr/bin/osascript");
            foreach (string a in new[] { "-e", "on run argv", "-e", "display notification (item 1 of argv) with title (item 2 of argv)", "-e", "end run", text, title }) p.ArgumentList.Add(a);
            using (Process.Start(p)) { }
        }

        static void Complain(string[] wrong) { if (wrong.Length > 0) Say("Some cats in your cats folder can't be used. " + string.Join(". ", wrong) + "."); }

        static void LookForCats()
        {
            try
            {
                var wrong = CatArt.FindCats(CatsFolder);
                if (wrong == null) return;
                look = Math.Max(0, Array.IndexOf(CatArt.Cats, Settings.Get("Cat")));
                Complain(wrong);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        static void OpenCatsFolder()
        {
            try { CatArt.WriteTemplate(CatsFolder); using (Process.Start("/usr/bin/open", new[] { CatsFolder })) { } }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Say("I couldn't open the cats folder. " + e.Message); }
        }

        static void Rename(Cat cat)
        {
            string name = Question("What is she called?", cat.Name, 20);
            if (name == null) return;
            cat.Name = name;
            Settings.Set(cat.Second ? "SecondName" : "Name", name);
        }

        static string Question(string question, string now, int longest)
        {
            if (naming) return null;
            naming = true;
            string answer = Mac.Ask(question, now, longest);
            naming = false;
            return answer;
        }

        static void AskReminder(int minutes)
        {
            string what = Question("What should she remind you of?", "", 100);
            if (what != null) Mind.Reminders.Add(what, DateTime.UtcNow.AddMinutes(minutes));
        }

        /// <param name="minutes">0 goes on until you stop, and below 0 asks how long.</param>
        static void AskFocus(int minutes)
        {
            if (minutes < 0)
            {
                string typed = Question("How many minutes? From 5 to " + FocusTimer.Longest + ".", "", 3);
                if (typed == null) return;
                if (!int.TryParse(typed, out minutes) || minutes < Study.Shortest || minutes > FocusTimer.Longest) { Say("Give me a number of minutes, from 5 to " + FocusTimer.Longest + "."); return; }
            }
            string goal = Question("What do you want to finish? You can leave it empty.", "", 80);
            if (goal != null) Mind.StartFocus(minutes, goal, DateTime.UtcNow);
        }

        static void AskServer()
        {
            string link = Question("Paste the link from your own server. Leave it empty to stop.", Mind.Sync.Address, 300);
            if (link == null || link == Mind.Sync.Address) return;
            string wrong = Mind.Sync.Use(link);
            if (wrong != null) Say(wrong);
        }

        static void AskPlace()
        {
            string place = Question("Which town are you in? It is sent to open-meteo.com. Leave it empty to stop.", Mind.Weather.Place, 60);
            if (place != null && place != Mind.Weather.Place) Mind.Weather.Set(place);
        }

        // ---- menu: the same as on Windows ----

        public static void FillMenu(Mac.MacMenu menu, Cat cat)
        {
            LookForCats();
            var brain = cat.Brain;
            menu.Add("Pet " + (cat.Name == "" ? "her" : cat.Name), brain.Pet);
            if (Mind.Question != null) menu.Add(Mind.Question, () => reply = true);
            menu.Add("Give a treat", () => Throw(Toss.Treat));
            if (Mind.Study.Fish > 0) menu.Add("Give a golden fish (" + Mind.Study.Fish + ")", () => Throw(Toss.Fish));
            var play = menu.Group("Play");
            play.Add("Throw yarn", () => Throw(Toss.Yarn));
            play.Add("Wind-up mouse", () => Throw(Toss.Mouse));
            play.Add("Laser pointer", StartLaser);
            play.Add("Go for a walk", () =>
            {
                double left = displays.Min(d => d.Left), wide = displays.Max(d => d.Right) - left;
                brain.WalkTo(left + wide * (brain.X > left + wide / 2 ? .15 : .75));
            });
            play.Add("Meow", () => brain.Meow());
            var nap = menu.Group("Nap");
            nap.Add("Short nap", () => brain.Nap(false, Scale));
            nap.Add("Long nap", () => brain.Nap(true, Scale));
            var focus = menu.Group("Focus");
            var now = DateTime.UtcNow;
            if (Mind.Focus.Running)
            {
                if (Mind.Focus.Goal != "") focus.Note(Study.Short(Mind.Focus.Goal));
                focus.Add("Stop (" + (Mind.Focus.Open ? Mind.Focus.MinutesDone(now) + " min so far)" : Mind.Focus.MinutesLeft(now) + " min left)"), () => Mind.StopFocus(DateTime.UtcNow));
            }
            else
            {
                if (Mind.Focus.OnBreak) focus.Add("End the break (" + Mind.Focus.MinutesLeft(now) + " min left)", Mind.Focus.EndRest);
                foreach (int m in new[] { 25, 50 }) focus.Add(m + " minutes…", () => AskFocus(m));
                focus.Add("Another time…", () => AskFocus(-1));
                focus.Add("Until I stop…", () => AskFocus(0));
            }
            focus.Line();
            var week = focus.Group("Plan for the week");
            foreach (int d in new[] { 0, 2, 3, 4, 5, 6, 7 }) week.Add(d == 0 ? "No plan" : "Study on " + d + " days", () => Mind.Study.Target = d, d == Mind.Study.Target);
            var remind = menu.Group("Remind me");
            foreach (int m in new[] { 5, 10, 20, 30, 60, 120 }) remind.Add(m < 60 ? "In " + m + " minutes…" : m == 60 ? "In an hour…" : "In " + m / 60 + " hours…", () => AskReminder(m));
            if (Mind.Reminders.Waiting.Count > 0) remind.Line();
            foreach (var item in Mind.Reminders.Waiting) remind.Add(Companion.Title(item), () => Mind.Reminders.Remove(item));
            menu.Line();

            var looks = menu.Group("Looks");
            var which = looks.Group("Cat");
            for (int i = 0; i < CatArt.Cats.Length; i++) { int n = i; which.Add(CatArt.Cats[i], () => { look = n; Settings.Set("Cat", CatArt.Cats[n]); }, i == look); }
            which.Line();
            which.Add("Open cats folder", OpenCatsFolder);
            Choices(looks.Group("Hat"), Mind.Hats, hat, i => { hat = i; Settings.Set("Hat", i.ToString()); });
            Choices(looks.Group("Size"), new[] { "Small", "Normal", "Big" }, size, i => { size = i; Settings.Set("Size", i.ToString()); });
            looks.Line();
            looks.Add(Mind.Weather.Place == "" ? "Dress for the weather…" : "Weather in " + Mind.Weather.Place + "…", AskPlace);
            looks.Add("Name her…", () => Rename(cat));
            var diary = menu.Group("Diary");
            foreach (string line in Mind.Diary.Lines(DateTime.Now, born)) diary.Note(line);
            var studied = Mind.Study.Lines(DateTime.Now);
            if (studied.Length > 0) diary.Line();
            foreach (string line in studied) diary.Note(line);
            var finds = menu.Group("Her finds");
            var counts = Mind.Collection.Counts;
            finds.Note(counts.Count(n => n > 0) + " of " + counts.Length + (counts.Sum() == 0 ? ". She looks for them while you focus." : ""));
            finds.Line();
            for (int i = 0; i < counts.Length; i++)
            {
                int n = i;
                if (counts[i] == 0) finds.Note("???"); else finds.Add(Collection.Line(i, counts[i]), () => PutDown(Toss.Gift, n));
            }

            var set = menu.Group("Settings");
            set.Add("Second cat", () =>
            {
                Settings.Set("SecondCat", cats.Count == 1);
                if (cats.Count == 1) Invite(); else { cats[1].Window.Close(); cats.RemoveAt(1); }
            }, cats.Count > 1);
            set.Add("Bed", () => Furnish(false, cat), bedOut && !box);
            set.Add("Cardboard box", () => Furnish(true, cat), bedOut && box);
            set.Line();
            Toggle(set, "Stay on the Dock", "StayOnTaskbar", stay, on => stay = on);
            Toggle(set, "Pounce on the mouse", "Pounce", pounce, on => pounce = on);
            set.Add("Paw along when I type", () => Mind.Paws = !Mind.Paws, Mind.Paws);
            Toggle(set, "Sounds", "Sounds", sounds, on => sounds = on);
            Toggle(set, "Break reminder", "BreakReminder", breaks, on => breaks = on);
            var quiet = set.Group("Quiet times");
            Choices(quiet, new[] { "Off", "Make no sound", "Hide" }, (int)Mind.Quiet.Mode, i => Mind.Quiet.Mode = (QuietTimes.Kind)i);
            quiet.Line();
            var hours = Enumerable.Range(0, 24).Select(h => h.ToString("00") + ":00").ToArray();
            Choices(quiet.Group("From"), hours, Mind.Quiet.From, i => Mind.Quiet.From = i);
            Choices(quiet.Group("Until"), hours, Mind.Quiet.Until, i => Mind.Quiet.Until = i);
            quiet.Add("Only on weekdays", () => Mind.Quiet.Weekdays = !Mind.Quiet.Weekdays, Mind.Quiet.Weekdays);
            set.Line();
            set.Add(Mind.Sync.Address == "" ? "Sync between PCs…" : Mind.Sync.Status + "…", AskServer);
            Toggle(set, "Update automatically", "AutoUpdate", autoUpdate, on => autoUpdate = on);
            set.Add("Open at login", () =>
            {
                try { Settings.StartAtLogin = !Settings.StartAtLogin; }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Say("That didn't work. " + e.Message); }
            }, Settings.StartAtLogin);
            menu.Line();

            if (SentAway) menu.Add("Come back", () => HideUntil(DateTime.MinValue));
            else
            {
                var away = menu.Group("Hide");
                away.Add("For an hour", () => HideUntil(DateTime.Now.AddHours(1)));
                away.Add("Until tomorrow", () => HideUntil(DateTime.Now.AddHours(-6).Date.AddHours(30)));
            }
            menu.Add("Quit", Mac.Quit);
        }

        static void Toggle(Mac.MacMenu to, string title, string name, bool now, Action<bool> set) { to.Add(title, () => { set(!now); Settings.Set(name, !now); }, now); }

        static void Choices(Mac.MacMenu to, string[] names, int now, Action<int> set)
        {
            for (int i = 0; i < names.Length; i++) { int n = i; to.Add(names[i], () => set(n), i == now); }
        }

        // ---- self-test: run with --selftest, on a real screen. One step a tick; nothing is saved ----

        static IEnumerator<int> steps;

        static void Check(bool ok, string what)
        {
            Console.WriteLine((ok ? "ok: " : "FAIL: ") + what);
            Console.Out.Flush();
            if (!ok) Environment.Exit(1);
        }

        static IEnumerable<int> SelfTest()
        {
            IEnumerable<int> Until(double seconds, Func<bool> done) { double end = clock.Elapsed.TotalSeconds + seconds; while (clock.Elapsed.TotalSeconds < end && !done()) yield return 0; }
            var brain = cats[0].Brain;
            stay = true; size = 1;
            foreach (int i in Until(3, () => false)) yield return i;
            Check(cats[0].Window.Visible && brain.Feet == (int)displays[0].Floor, $"she sits on the Dock line at {brain.Feet}, screen {displays[0].Right}x{displays[0].Bottom} at {displays[0].Sharpness}x, {windows.Count} windows, {menuBars.Count} menu bars");
            Mac.ProcessorTime(out _, out double ran);
            Check(ran > 0 && Mac.IdleSeconds() >= 0, "reads the processor and idle time");

            toy = new Yarn(cats[0].Middle - 200, brain.Feet - 200, 0, Toss.Treat); toyWindow = new Mac.Overlay(false);
            foreach (int i in Until(40, () => brain.Pose == Pose.Eat)) yield return i;
            Check(brain.Pose == Pose.Eat, "eats a treat");
            foreach (int i in Until(6, () => brain.Pose == Pose.Happy && toy == null)) yield return i;
            Check(brain.Pose == Pose.Happy && toy == null, "and is happy with it");

            StartLaser();
            foreach (int i in Until(1, () => false)) yield return i;
            Check(dot.Visible, "shows the laser dot");
            laserLeft = .01;
            foreach (int i in Until(.5, () => false)) yield return i;
            Check(!dot.Visible, "and puts it away");

            PutBed(cats[0].Middle - 100, brain.Feet);
            foreach (int i in Until(1, () => false)) yield return i;
            Check(bed.Visible, "puts her bed on the Dock line");
            brain.Nap(true, Scale);
            foreach (int i in Until(20, () => brain.Pose == Pose.Nest)) yield return i;
            foreach (int i in Until(.3, () => false)) yield return i;
            Check(brain.Pose == Pose.Nest && !bed.Visible, "sleeps in it");
            Invite();
            cats[1].Brain.Meow(8);
            foreach (int i in Until(4, () => false)) yield return i;            // time for a picture of the screen
            Check(cats[1].Window.Visible, "has a friend");
            foreach (var c in cats) c.Brain.Pet();
            box = true; brain.Nap(true, Scale);
            foreach (int i in Until(20, () => brain.Pose == Pose.BoxNap)) yield return i;
            Check(brain.Pose == Pose.BoxNap, "sleeps in a cardboard box");
            TakeBed();
            box = false;

            toy = new Yarn(cats[0].Middle - 150, brain.Feet - 100, 0, Toss.Mouse);
            bool ran2 = false;
            foreach (int i in Until(60, () => toy == null)) { ran2 |= toyWindow.Visible; yield return i; }
            Check(ran2 && toy == null, "chases the wind-up mouse");

            Mind.StartFocus(25, "", DateTime.UtcNow);
            foreach (int i in Until(15, () => brain.Asleep)) yield return i;
            Check(brain.Asleep, "sleeps while you focus");
            Mind.StopFocus(DateTime.UtcNow);
            foreach (int i in Until(2, () => !brain.Asleep)) yield return i;
            Check(!brain.Asleep, "wakes when you stop");
            PutDown(Toss.Gift, 11);
            foreach (int i in Until(1, () => false)) yield return i;
            Check(toyWindow.Visible && toy != null, "puts down something she found");
            toy = null; toyWindow.Hide();

            Mac.Play(Sounds.Meow(new Random(1)));
            Mac.TestMenu(m => FillMenu(m, cats[0]));
            HideUntil(DateTime.Now.AddSeconds(2));
            foreach (int i in Until(1, () => false)) yield return i;
            Check(!cats[0].Window.Visible && !cats[1].Window.Visible, "hides");
            foreach (int i in Until(2, () => false)) yield return i;
            Check(cats[0].Window.Visible, "and comes back");
            cats[1].Window.Close(); cats.RemoveAt(1);

            cats[0].Window.Down(); brain.PickUp(); brain.Feet = 300; cats[0].Window.Up();
            brain.PickUp(); brain.Drop(0, 0, Scale);
            foreach (int i in Until(20, () => brain.Pose == Pose.Sit)) yield return i;
            Check(brain.Feet == (int)displays[0].Floor, "lands on the Dock line when dropped");
        }
    }
}
