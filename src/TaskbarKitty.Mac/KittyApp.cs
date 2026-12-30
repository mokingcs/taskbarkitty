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
            double scale = KittyApp.Scale;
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
            if (heard == Pose.Meow || heard == Pose.Happy) Mac.Speaks = DateTime.UtcNow.AddSeconds(3);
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
        static int hat, hat2, size = CatArt.Normal, look, look2;
        static bool calm, stay, pounce, sounds, breaks, naming, autoUpdate;
        static double nextUpdateCheck = 30;
        static bool checking, leaving, askedForUpdate;
        static Task<(string Version, string Problem)> update;

        static readonly List<Cat> cats = new List<Cat>();
        static Yarn toy;
        static Mac.Overlay toyWindow, dot, bed;
        static double laserLeft, bedX, bedY, bedGrip;
        static bool bedOut, bedHeld, lowBattery, box;

        static List<Display> displays;
        static List<Box> windows = new List<Box>();
        static List<NSRect> menuBars = new List<NSRect>();
        static double lastTick, nextLook, lastWindows = -1;

        /// <summary>Points per cat unit. The pictures are drawn sharper than that on a Retina screen.</summary>
        public static double Scale { get { return CatArt.Scale(size); } }
        static bool SentAway { get { return hiddenUntil > DateTime.Now || !Testing && Mind.Quiet.Hides(DateTime.Now); } }

        static void Main(string[] args)
        {
            if (args.Contains("--test-update")) { TestUpdate(); return; }
            if (Testing) steps = SelfTest().GetEnumerator();
            bool updated = Updater.CleanUp();
            var wrong = CatArt.FindCats(CatsFolder);                // before her looks, which are remembered by name
            ReadSettings();
            Mac.Start(Tick, m => FillMenu(m, cats[0]), OpenApp);
            displays = Mac.Displays();

            Invite();
            Mind.Room.Card = () => Room.CardOf(cats[0].Name, Mind.Female, CatArt.KnownLook(look), (int)Wear);
            if (Settings.On("SecondCat")) Invite();
            var at = Settings.Get("Bed").Split(',');
            if (at.Length == 2 && int.TryParse(at[0], out int x) && int.TryParse(at[1], out int y)) PutBed(x, y);
            Mac.ShowIcon();
            var kept = Shortcut.Read(Settings.Get("Shortcut"), true);
            if (kept != null) { if (Mac.UseKeys(kept, StartOrStop)) keys = kept; else Say("Another program uses " + kept.Title(true) + ". Choose other keys under Settings."); }
            if (updated) Say("Updated to " + Current.ToString(3) + ".");
            if (wrong != null) Complain(wrong);
            if (Settings.Unreadable) Say("I couldn't read my settings, so I leave them as they are. What you change now is forgotten when I quit.");
            meet = Mind.New && !Settings.Unreadable && !Testing;
            Mac.Run();
        }

        static void ReadLooks()
        {
            look = Math.Max(0, Array.IndexOf(CatArt.Cats, Settings.Get("Cat")));
            look2 = Array.IndexOf(CatArt.Cats, Settings.Get("SecondLook"));
            if (look2 < 0) look2 = CatArt.Beside(look);
        }

        static void ReadSettings()
        {
            born = Settings.Born;
            hiddenUntil = long.TryParse(Settings.Get("HiddenUntil"), out long t) && t > 0 && t < DateTime.MaxValue.Ticks ? new DateTime(t) : DateTime.MinValue;
            hat = Settings.Number("Hat", 0, CatArt.LastChoice); hat2 = Settings.Number("SecondHat", hat, CatArt.LastChoice); size = Settings.Number("CatSize", 0, CatArt.Largest); if (size < CatArt.Smallest) size = CatArt.SizeWas(Settings.Number("Size", 1, 2));
            ReadLooks();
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

        static bool meet;               // she is new here: her window opens by itself to say hello

        static void Tick()
        {
            double now = clock.Elapsed.TotalSeconds;
            if (meet) { meet = false; OpenApp(); }
            if (now - lastTick < Pace.Resting && Resting()) return;
            double dt = Math.Min(Pace.LongestStep, now - lastTick);
            lastTick = now;
            if (now >= nextLook)
            {
                nextLook = now + 2;
                displays = Mac.Displays();
                Mac.ProcessorTime(out double free, out double all);
                work.Measure(free, all, 2);
                lowBattery = Mac.LowBattery();
                calm = Settings.On("Calm", !Testing && Mac.LessMotion);
                Settings.Retry();
            }
            if (displays.Count == 0) return;                        // the lid is closed
            if (now - lastWindows >= Pace.Windows(!stay && !calm && !SentAway, cats.Any(c => c.Brain.InAir), cats.Any(c => c.Brain.OnWindow), Mac.ButtonDown())) { lastWindows = now; windows = Mac.Windows(out menuBars); }

            if (!Testing) Update(now);
            if (now >= nextNews) { nextNews = now + .25; Tell(); }

            var mouse = Mac.Mouse();
            double idle = Mac.IdleSeconds();
            var monitors = displays.Select(d => new Monitor { Left = (int)d.Left, Top = (int)d.Ceiling, Right = (int)d.Right, Floor = (int)d.Floor, CatHeight = (int)(CatArt.CatH * Scale) }).ToList();
            var climbable = stay || calm ? new List<Box>() : windows;
            List<Ledge> ledges = Ledges.Build(monitors, climbable), covered = Ledges.Build(monitors, climbable, true);

            Things(dt, idle, mouse, ledges);
            foreach (var cat in cats) Move(cat, dt, idle, mouse, ledges, covered);
            Mac.Hum(Mind.NoiseNow(DateTime.Now), Mind.Loudness);
            if (Testing && (!steps.MoveNext())) { Console.WriteLine("self-test passed"); Console.Out.Flush(); Environment.Exit(0); }
        }

        static NSPoint lastMouse;

        /// <summary>Nothing moves, so there is no need to look thirty times a second. The mouse does count: she has to be there before it clicks.</summary>
        static bool Resting()
        {
            var mouse = Mac.Mouse();
            bool moved = mouse.X != lastMouse.X || mouse.Y != lastMouse.Y;
            lastMouse = mouse;
            return !moved && toy == null && laserLeft <= 0 && !Mac.ButtonDown() && cats.All(c => c.Brain.Still || !c.Window.Visible);
        }

        static Hat Wear { get { return Worn(hat); } }
        static Hat Worn(int hat) { return hat == 0 ? Season.HatFor(DateTime.Now, born) : (Hat)(hat - 1); }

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
            brain.Calm = calm;
            brain.Sleepy = lowBattery || DateTime.Now.Hour < 5;
            brain.Hot = work.Hot;
            brain.Update(dt, ledges, Scale);

            var d = On(cat.Middle, brain.Feet - 1);
            bool hide = SentAway || !cat.Dragging && FullscreenOn(d);
            cat.Speak(sounds && !hide && !Mind.Quiet.Silent(DateTime.Now));
            if (hide) { cat.Window.Hide(); return; }
            double sharp = Scale * d.Sharpness;
            Show(cat.Window, art.Render(brain.Look, brain.Time, brain.FaceLeft, Worn(cat.Second ? hat2 : hat), sharp, cat.Second ? look2 : look, Mind.Weather.Wear), sharp, cat.Middle, brain.Feet);
            if (!cat.Dragging) cat.Window.CatchClicks(mouse);
        }

        static void Show(Mac.Overlay on, uint[] px, double sharp, double middle, double bottom)
        {
            double w = CatArt.W * Scale, h = CatArt.H * Scale;
            on.Show(px, (int)(CatArt.W * sharp), Math.Round(middle - w / 2), Math.Round(bottom - h), w, h);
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
                else { Show(bed, art.Render(box ? Thing.Box : Thing.Bed, box ? 0 : CatArt.Cushion, Scale * d.Sharpness), Scale * d.Sharpness, bedX, bedY); if (!bedHeld) bed.CatchClicks(mouse); }
            }

            Welcome(mouse);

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
                double sharp = Scale * On(mouse.X, mouse.Y).Sharpness;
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
                    if (Mac.MenuOpen || Mac.WindowOpen || naming || bedHeld || cats.Any(c => c.Dragging)) return;       // not in the middle of something
                    leaving = true;
                    Updater.StartAgain();
                    Mac.Quit();
                    return;
                }
                checking = false;
                string problem = update.IsCompletedSuccessfully ? update.Result.Problem : null;
                if (problem != null && Settings.Get("Told") != problem) { Settings.Set("Told", problem); Say(problem); }       // once is enough
            }
            else if (askedForUpdate || autoUpdate && now >= nextUpdateCheck)
            {
                checking = true;
                if (askedForUpdate) Settings.Set("Told", "");           // you asked, so you hear it again
                askedForUpdate = false;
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
                ReadLooks();
                Complain(wrong);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        static void OpenCatsFolder()
        {
            try { CatArt.WriteTemplate(CatsFolder); using (Process.Start("/usr/bin/open", new[] { CatsFolder })) { } }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Say("I couldn't open the cats folder. " + e.Message); }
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
            string what = Question("What should I remind you of?", "", 100);
            if (what != null) Mind.Reminders.Add(what, DateTime.UtcNow.AddMinutes(minutes));
        }

        // ---- menu: the same as on Windows ----

        public static void FillMenu(Mac.MacMenu menu, Cat cat)
        {
            var brain = cat.Brain;
            if (Mind.Question != null) menu.Add(Mind.Question, () => reply = true);
            menu.Add(Mind.StudyTitle(DateTime.UtcNow), StartOrStop);
            if (Mind.Focus.OnBreak) menu.Add((Mind.Focus.More ? "Start the next round (" : "End the break (") + Mind.Focus.MinutesLeft(DateTime.UtcNow) + " min left)", Mind.EndBreak);
            menu.Add("Open Taskbar Kitty", OpenApp);
            menu.Line();
            menu.Add("Give a treat", () => Throw(Toss.Treat));
            if (Mind.Study.Fish > 0) menu.Add("Give a golden fish (" + Mind.Study.Fish + ")", () => Throw(Toss.Fish));
            var play = menu.Group("Play");
            if (!calm) play.Add("Throw yarn", () => Throw(Toss.Yarn));
            if (!calm) play.Add("Wind-up mouse", () => Throw(Toss.Mouse));
            if (!calm) play.Add("Laser pointer", StartLaser);
            if (!calm) play.Add("Go for a walk", () =>
            {
                double left = displays.Min(d => d.Left), wide = displays.Max(d => d.Right) - left;
                brain.Stroll(left + wide * (brain.X > left + wide / 2 ? .15 : .75));
            });
            play.Add("Meow", () => brain.Meow());
            play.Add("Short nap", () => brain.Nap(false, Scale));
            play.Add("Long nap", () => brain.Nap(true, Scale));
            var remind = menu.Group("Remind me");
            foreach (int m in new[] { 5, 10, 20, 30, 60, 120 }) remind.Add(m < 60 ? "In " + m + " minutes…" : m == 60 ? "In an hour…" : "In " + m / 60 + " hours…", () => AskReminder(m));
            if (Mind.Reminders.Waiting.Count > 0) remind.Line();
            foreach (var item in Mind.Reminders.Waiting) remind.Add(Companion.Title(item), () => Mind.Reminders.Remove(item));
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

        // ---- friends' cats, asleep at the end of the Dock while their people study ----

        static readonly List<Mac.Overlay> visitors = new List<Mac.Overlay>();
        static List<Friend> pretend;                    // for the test

        static void Welcome(NSPoint mouse)
        {
            var d = displays[0];
            var here = SentAway || FullscreenOn(d) ? new List<Friend>() : pretend ?? Mind.Room.Visiting(DateTime.UtcNow);
            while (visitors.Count < here.Count) visitors.Add(new Mac.Overlay(true) { Up = () => { OpenApp(); panel.Show("friends"); } });
            double k = CatArt.Scale(CatArt.VisitorSize(size)), sharp = k * d.Sharpness, w = CatArt.W * k, h = CatArt.H * k;
            for (int i = 0; i < visitors.Count; i++)
            {
                if (i >= here.Count) { visitors[i].Hide(); continue; }
                visitors[i].Show(art.Render(here[i], i, clock.Elapsed.TotalSeconds, sharp), (int)(CatArt.W * sharp), Math.Round(d.Right - w - CatArt.Spot(here, i) * k), Math.Round(d.Floor - h), w, h);
                visitors[i].Tell(here[i].Name + (here[i].Subject == "" ? " is studying" : " is studying " + here[i].Subject));
                visitors[i].CatchClicks(mouse);
            }
        }

        // ---- her window ----

        static Panel panel;
        static double nextNews;

        static void OpenApp()
        {
            if (panel == null)
            {
                panel = new Panel(Mind, new Home());
                Mac.MakeWindow("Taskbar Kitty", Panel.Page(), message => { panel.Got(message, DateTime.UtcNow); Tell(); });
            }
            if (!Mac.WindowOpen) panel.Refresh();
            Mac.ShowWindow();
        }

        static void Tell()
        {
            if (panel == null) return;
            Mind.Watched = Mac.WindowOpen;
            if (!Mind.Watched) Mind.Room.Watched = false;
            if (Mind.Watched) foreach (string call in panel.News(DateTime.Now)) Mac.RunScript("kitty." + call);
        }

        static void StartOrStop()
        {
            if (Mind.Focus.Running) Mind.StopFocus(DateTime.UtcNow);
            else if (Mind.Usual == "") OpenApp();
            else Mind.StartFocus(0, "", DateTime.UtcNow, Mind.Usual);
        }

        static Shortcut keys;

        static string UseKeys(Shortcut wanted)
        {
            if (!Mac.UseKeys(wanted, StartOrStop))
            {
                if (keys != null) Mac.UseKeys(keys, StartOrStop);
                return "Another program already uses " + wanted.Title(true) + ". Choose other keys.";
            }
            keys = wanted;
            Settings.Set("Shortcut", wanted?.Kept ?? "");
            return null;
        }

        /// <summary>What her window can see and change here.</summary>
        sealed class Home : IHome
        {
            public string System { get { return "Mac"; } }
            public int Cat { get { return look; } set { look = value; Settings.Set("Cat", CatArt.Cats[value]); ReadLooks(); } }
            public int SecondLook { get { return look2; } set { look2 = value; Settings.Set("SecondLook", CatArt.Cats[value]); } }
            public int Hat { get { return hat; } set { hat = value; Settings.Set("Hat", value.ToString()); hat2 = Settings.Number("SecondHat", hat, CatArt.LastChoice); } }
            public int SecondHat { get { return hat2; } set { hat2 = value; Settings.Set("SecondHat", value.ToString()); } }
            public int Size
            {
                get { return size; }
                set
                {
                    double was = Scale;
                    size = value; Settings.Set("CatSize", value.ToString());
                    foreach (var cat in cats) cat.Brain.X += CatArt.W * (was - Scale) / 2;          // they grow from the middle
                }
            }
            public string Name { get { return cats[0].Name; } set { cats[0].Name = value; Settings.Set("Name", value); } }
            public string SecondName { get { return Settings.Get("SecondName"); } set { if (cats.Count > 1) cats[1].Name = value; Settings.Set("SecondName", value); } }
            public DateTime Born { get { return born; } }
            public void LookForCats() { KittyApp.LookForCats(); }
            public void OpenCatsFolder() { KittyApp.OpenCatsFolder(); }
            public void CheckForUpdate() { if (!checking) askedForUpdate = true; }
            public void Feed() { Throw(Toss.Fish); }
            public void Show(int find) { PutDown(Toss.Gift, find); }
            public bool DecimalComma { get { return Mac.DecimalComma; } }
            public Shortcut Keys { get { return keys; } }
            public string UseKeys(Shortcut wanted) { return KittyApp.UseKeys(wanted); }

            public bool CopyPicture(byte[] png) { return Mac.CopyPicture(png); }
            public void SavePicture(string name, byte[] png)
            {
                string where = Mac.AskWhere(name);
                if (where == null) return;
                try { File.WriteAllBytes(where, png); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Say("I couldn't save that. " + e.Message); }
            }

            public void Save(string name, string text)
            {
                string where = Mac.AskWhere(name);
                if (where == null) return;
                try { File.WriteAllText(where, text, new System.Text.UTF8Encoding(true)); }      // Excel needs the mark at the start to see the accents
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Say("I couldn't save that. " + e.Message); }
            }

            /// <summary>What you can do with her without a mouse. Everything lands next to her.</summary>
            public void Play(string game)
            {
                var brain = cats[0].Brain;
                double left = displays.Min(d => d.Left), wide = displays.Max(d => d.Right) - left;
                switch (game)
                {
                    case "pet": brain.Pet(); break;
                    case "treat": PutDown(Toss.Treat, -1); break;
                    case "yarn": PutDown(Toss.Yarn, -1); Mind.Did(Deed.Played); break;
                    case "mouse": PutDown(Toss.Mouse, -1); Mind.Did(Deed.Played); break;
                    case "walk": brain.Stroll(left + wide * (brain.X > left + wide / 2 ? .15 : .75)); break;
                    case "meow": brain.Meow(); break;
                    case "nap": brain.Nap(true, Scale); break;
                }
            }

            public bool this[string name]
            {
                get
                {
                    switch (name)
                    {
                        case "SecondCat": return cats.Count > 1;
                        case "Bed": return bedOut && !box;
                        case "Box": return bedOut && box;
                        case "StayOnTaskbar": return stay;
                        case "Pounce": return pounce;
                        case "Sounds": return sounds;
                        case "BreakReminder": return breaks;
                        case "AutoUpdate": return autoUpdate;
                        case "StartUp": return Settings.StartAtLogin;
                        case "Calm": return calm;
                        default: return false;
                    }
                }
                set
                {
                    if (value == this[name]) return;
                    switch (name)
                    {
                        case "SecondCat": if (value) Invite(); else { cats[1].Window.Close(); cats.RemoveAt(1); } break;
                        case "Bed": Furnish(false, cats[0]); return;
                        case "Box": Furnish(true, cats[0]); return;
                        case "StayOnTaskbar": stay = value; break;
                        case "Pounce": pounce = value; break;
                        case "Sounds": sounds = value; break;
                        case "BreakReminder": breaks = value; break;
                        case "AutoUpdate": autoUpdate = value; break;
                        case "Calm": calm = value; break;
                        case "StartUp":
                            try { Settings.StartAtLogin = value; }
                            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Say("That didn't work. " + e.Message); }
                            return;
                    }
                    Settings.Set(name, value);
                }
            }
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
            stay = true; size = CatArt.Normal;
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

            Check(!Mac.InDock, "has no Dock icon without her window");
            Mac.TestReopen();
            foreach (int i in Until(20, () => panel != null && panel.Ready)) yield return i;
            Check(Mac.WindowOpen && Mac.InDock, "opening the app again opens her window, with a Dock icon");
            Mac.MinimizeWindow();
            foreach (int i in Until(2, () => false)) yield return i;
            Check(!Mac.WindowOpen && Mac.InDock, "keeps the icon while it is minimized");
            Mac.TestReopen();
            foreach (int i in Until(5, () => Mac.WindowOpen)) yield return i;
            Check(Mac.WindowOpen, "and comes back from there");
            Mac.RunScript(Panel.Visit);
            foreach (int i in Until(10, () => panel.Said != null)) yield return i;
            Check(panel.Said == "visited", "shows every part of her window: " + (panel.Said ?? "no answer"));
            foreach (int i in Until(5, () => Mind.Study.Subjects.Count == 1)) yield return i;
            foreach (int i in Until(1, () => false)) yield return i;
            Mac.RunScript(Panel.Begin);
            foreach (int i in Until(5, () => Mind.Focus.Running)) yield return i;
            Check(Mind.Focus.Running && Mind.Focus.Subject == "Maths <b>", "starts a subject from there: " + panel.Said);
            Console.WriteLine("her window is open"); Console.Out.Flush();
            foreach (int i in Until(4, () => false)) yield return i;            // time for a picture of the screen
            StartOrStop();
            Mac.CloseWindow();
            foreach (int i in Until(1, () => false)) yield return i;
            Check(!Mind.Focus.Running && !Mac.WindowOpen && !Mind.Watched, "and closes again");
            Check(!Mac.InDock && cats[0].Window.Visible, "which takes the Dock icon away, but not her");

            pretend = Enumerable.Range(1, 5).Select(i => new Friend { Login = "f" + i, Look = CatArt.Cats[i % CatArt.Cats.Length], Hat = i, Subject = "Maths" }).Take(4).ToList();
            foreach (int i in Until(1, () => false)) yield return i;
            Check(visitors.Count == 4 && visitors.All(v => v.Visible), "four friends' cats come over");
            Console.WriteLine("visitors are here"); Console.Out.Flush();
            foreach (int i in Until(4, () => false)) yield return i;
            visitors[2].Up();
            foreach (int i in Until(2, () => false)) yield return i;
            Check(Mac.WindowOpen && Mind.Room.Watched, "a click on one opens the page with friends");
            Mac.CloseWindow(); pretend = null;
            foreach (int i in Until(1, () => false)) yield return i;
            Check(visitors.All(v => !v.Visible) && !Mind.Room.Watched, "and they go home again");

            double middle = cats[0].Middle;
            foreach (int s in new[] { CatArt.Smallest, 7, 13, CatArt.Largest, CatArt.Normal })
            {
                new Home().Size = s;
                Check(Math.Abs(cats[0].Middle - middle) < .01, "stays where she is at size " + s);
                foreach (int i in Until(1, () => false)) yield return i;
                Check(cats[0].Window.Visible && brain.Feet == (int)displays[0].Floor, "with her paws on the Dock line");
                middle = cats[0].Middle;
            }

            Mac.Play(Sounds.Meow(new Random(1)));
            for (int kind = 1; kind < Ambience.Kinds.Length; kind++) { Mac.Hum(kind, 1); Check(Mac.Humming, "plays " + Ambience.Kinds[kind].ToLowerInvariant() + " while you study"); }
            Mac.Hum(0, 1); Check(!Mac.Humming, "and stops");
            Mac.TestMenu(m => FillMenu(m, cats[0]));
            var some = Shortcut.Read("15,F9,120", true);
            Check(UseKeys(some) == null && keys == some && UseKeys(null) == null && keys == null, "takes a shortcut and gives it back");
            Console.WriteLine("less motion: " + Mac.LessMotion + ", decimal comma: " + Mac.DecimalComma);
            foreach (string game in new[] { "pet", "treat" }) new Home().Play(game);
            foreach (int i in Until(30, () => brain.Pose == Pose.Eat)) yield return i;
            Check(brain.Pose == Pose.Eat, "is fed from the window");
            foreach (int i in Until(8, () => toy == null)) yield return i;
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
