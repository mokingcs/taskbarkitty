using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace TaskbarKitty
{
    sealed partial class CatWindow : Form
    {
        readonly CatArt art = new CatArt();
        readonly CatBrain brain = new CatBrain(new Random());
        readonly Timer timer = new Timer { Interval = 33 };
        static readonly Stopwatch clock = Stopwatch.StartNew();
        readonly NotifyIcon tray;           // only the first cat has one
        readonly CatWindow first;           // null for the first cat herself
        CatWindow second;
        readonly ContextMenuStrip menu = new ContextMenuStrip();

        // Shared by both cats, so the menu of either one changes both.
        static readonly string CatsFolder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TaskbarKitty", "cats");
        static readonly string[] badCats = CatArt.FindCats(CatsFolder);         // before Settings.Cat, which looks her up by name
        static int hat = Settings.Hat, hat2 = Settings.SecondHat, size = Settings.Size, cat = Settings.Cat, cat2 = Settings.SecondLook;
        static bool calm = Settings.Calm, stay = Settings.StayOnTaskbar, pounce = Settings.Pounce, sounds = Settings.Sounds, breaks = Settings.BreakReminder, autoUpdate = Settings.AutoUpdate;

        static readonly DateTime born = Settings.Born;
        static readonly Companion mind = new Companion(Settings.Get, Settings.Set, Updater.Fetch, Updater.Post, Program.Testing ? null :
            System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TaskbarKitty", "journal.txt"));
        static DateTime hiddenUntil = Settings.HiddenUntil;
        static bool SentAway { get { return hiddenUntil > DateTime.Now || mind.Quiet.Hides(DateTime.Now); } }

        static Yarn yarn;
        static double laserLeft;            // seconds until the laser pointer switches itself off
        ToyWindow ball, dot;
        static BedWindow bed;               // null when it is put away
        static bool box = Settings.Box;     // a cardboard one
        readonly BreakClock clockOff = new BreakClock();
        double nextUpdateCheck = 30, lastLook;
        static readonly Workload work = new Workload();
        static bool lowBattery;
        string link;                        // what a click on her last message opens
        volatile bool updated, checking;
        bool askedForUpdate;
        /// <summary>A newer exe is in place: start it once this one has gone.</summary>
        public bool Restart { get; private set; }

        /// <summary>Which cat this one is.</summary>
        int Who { get { return first == null ? cat : cat2; } }
        double lastTick, lastOnTop;
        static System.Collections.Generic.List<Box> windows = new System.Collections.Generic.List<Box>();     // both cats look at the same ones
        static double lastWindows = -1;
        int keyPresses;                     // since the last full tick
        bool placed, hidden;
        string called;                      // her own name, or empty
        static bool naming;
        Pose heard;                         // the pose she last made a sound for
        static System.Media.SoundPlayer voice;
        static readonly Random chance = new Random();

        Rectangle screen;
        double scale = 2;
        uint[] shown;
        int shownX, shownY;

        bool pressed, dragging;
        Point pressedAt, lastMouse;
        double throwX, throwY;

        public CatWindow(CatWindow first = null)
        {
            this.first = first;
            Text = first == null ? "Taskbar Kitty" : "Taskbar Kitty 2";
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

            called = first == null ? Settings.Name : Settings.SecondName;
            brain.Did = mind.Did;
            BuildMenu();
            if (first == null)
            {
                mind.Room.Card = () => Room.CardOf(called, mind.Female, CatArt.KnownLook(cat), (int)Wear);
                tray = new NotifyIcon { Icon = Icon, Text = Title, ContextMenuStrip = menu, Visible = true };
                tray.MouseClick += (s, e) => { if (e.Button != MouseButtons.Left) return; if (SentAway) HideUntil(DateTime.MinValue); else Clicked(); };
                tray.BalloonTipClicked += (s, e) => { if (link != null) Process.Start(link); };
                if (Settings.Bed != null) PutBed(Settings.Bed);
                if (badCats != null) Complain(badCats);
                if (Settings.SecondCat) Invite(true);
            }

            timer.Tick += (s, e) => Tick();
            timer.Start();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var p = base.CreateParams;
                p.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
                return p;
            }
        }

        protected override void WndProc(ref Message m)
        {
            // Petting her must never steal focus from what is being typed.
            if (m.Msg == Native.WM_MOUSEACTIVATE) { m.Result = (IntPtr)Native.MA_NOACTIVATE; return; }
            if (m.Msg == Native.WM_HOTKEY) { BeginInvoke((Action)StartOrStop); return; }
            base.WndProc(ref m);
        }

        void Tick()
        {
            double now = clock.Elapsed.TotalSeconds;
            if (first == null) keyPresses += Native.KeyPresses();       // Windows only tells about the last one, so look often
            if (now - lastTick < Pace.Resting && Resting) return;
            double dt = Math.Min(Pace.LongestStep, now - lastTick);
            lastTick = now;
            if (OpenedAgain != null && OpenedAgain.WaitOne(0)) OpenApp();

            if (!placed)
            {
                placed = true;
                var main = Screen.PrimaryScreen;
                brain.X = main.Bounds.Left + main.Bounds.Width * (first == null ? 0.7 : 0.3);
                brain.Feet = Native.TaskbarTop(main);
                if (first == null) TakeKeys();
            }

            screen = Screen.FromPoint(new Point((int)(brain.X + CatArt.W * scale / 2), (int)brain.Feet - 1)).Bounds;
            double was = scale;
            scale = ScaleOn(screen);
            brain.X += CatArt.W * (was - scale) / 2;            // she grows from the middle
            int w = (int)(CatArt.W * scale), h = (int)(CatArt.H * scale);

            if (dragging) Drag(dt);
            var monitors = Screen.AllScreens.Select(s => new Monitor
            {
                Left = s.Bounds.Left, Top = s.Bounds.Top, Right = s.Bounds.Right,
                Floor = Native.TaskbarTop(s), CatHeight = (int)(CatArt.CatH * ScaleOn(s.Bounds)),
            }).ToList();
            var friend = (first ?? second)?.brain;
            if (now - lastWindows >= Pace.Windows(!stay && !calm && !SentAway, brain.InAir || friend?.InAir == true, brain.OnWindow || friend?.OnWindow == true, MouseButtons != MouseButtons.None))
            {
                lastWindows = now;
                windows = Native.Windows();
            }
            var climbable = stay || calm ? new System.Collections.Generic.List<Box>() : windows;
            var ledges = Ledges.Build(monitors, climbable);
            brain.Covered = Ledges.Build(monitors, climbable, true);

            double idle = Native.IdleSeconds();
            var cursor = Cursor.Position;
            brain.MouseX = pounce ? cursor.X : double.NaN; brain.MouseY = cursor.Y;
            brain.Away = idle >= BreakClock.Pause;
            if (first == null) Chores(dt, now, idle, ledges, windows);
            brain.BedX = bed == null ? double.NaN : bed.At.X;
            brain.BedY = bed == null ? 0 : bed.At.Y + 1;
            brain.Sleepy = lowBattery || DateTime.Now.Hour < 5;
            brain.Hot = work.Hot;
            var other = first ?? second;
            brain.Friend = other?.brain;
            brain.BedTaken = other != null && other.brain.InBed;
            brain.BedIsBox = box;
            brain.Calm = calm;
            brain.Toy = yarn;
            brain.LaserX = laserLeft > 0 ? cursor.X : double.NaN;
            brain.Update(dt, ledges, scale);

            if (first == null && now >= nextNews) { nextNews = now + .25; window?.Tell(); }
            bool hide = SentAway || !dragging && FullscreenOn(screen, windows);
            if (first == null && yarn != null) ball.Visible = !hide && !(yarn.Food && (brain.Pose == Pose.Eat || second != null && second.brain.Pose == Pose.Eat));      // she has it in her paws
            if (first == null && laserLeft > 0) dot.Visible = !hide;
            Speak(hide || mind.Quiet.Silent(DateTime.Now));
            if (first == null) StudySound.Tick(mind.NoiseNow(DateTime.Now), mind.Loudness, now < speaks);
            if (hide != hidden) { hidden = hide; Visible = !hide; shown = null; }
            if (hidden) return;

            if (now - lastOnTop > 1 && !menu.Visible) { lastOnTop = now; Native.KeepOnTop(Handle); }
            Draw(w, h);
        }

        /// <summary>Nothing moves, so there is no need to look thirty times a second.</summary>
        bool Resting { get { return placed && yarn == null && laserLeft <= 0 && MouseButtons == MouseButtons.None && (hidden || brain.Still); } }

        /// <summary>Meows and purrs as she starts to, and stops purring when she does.</summary>
        void Speak(bool quiet)
        {
            if (brain.Pose == heard) return;
            bool purred = heard == Pose.Happy;
            heard = brain.Pose;
            if (purred) voice?.Stop();
            if (!sounds || quiet || heard != Pose.Meow && heard != Pose.Happy) return;
            voice?.Dispose();
            voice = new System.Media.SoundPlayer(new System.IO.MemoryStream(heard == Pose.Meow ? Sounds.Meow(chance) : Sounds.Purr(chance)));
            voice.Play();
            speaks = clock.Elapsed.TotalSeconds + 3;
        }
        static double speaks;                // until then, so that the rain waits

        static bool FullscreenOn(Rectangle on, System.Collections.Generic.List<Box> windows)
        {
            return Native.FullscreenOn(on) || Ledges.Fullscreen(windows, on.Left, on.Top, on.Right, on.Bottom);
        }

        /// <param name="at">Null puts it away.</param>
        static void PutBed(Point? at)
        {
            Settings.Bed = at;
            if (at == null) { bed?.Dispose(); bed = null; return; }
            if (bed != null) { bed.At = at.Value; return; }
            bed = new BedWindow { At = at.Value };
            bed.Moved += () => Settings.Bed = bed.At;
        }

        /// <summary>The things only one of the two cats needs to look after.</summary>
        void Chores(double dt, double now, double idle, System.Collections.Generic.List<Ledge> ledges, System.Collections.Generic.List<Box> windows)
        {
            if (bed != null)
            {
                var on = Screen.FromPoint(bed.At);
                double zoom = ScaleOn(on.Bounds);
                bed.Settle(art.Render(box ? Thing.Box : Thing.Bed, box ? 0 : CatArt.Cushion, zoom), zoom, on, Native.TaskbarTop(on));
                // While she lies in it, the bed is part of her own picture.
                bool used = !hidden && brain.InBed || second != null && !second.hidden && second.brain.InBed;
                bed.Visible = !SentAway && !used && !FullscreenOn(on.Bounds, windows);
            }

            Welcome(windows);

            if (yarn != null)
            {
                yarn.Update(dt, ledges, scale);
                if (yarn.Done) { yarn = null; ball.Hide(); }
                else DrawToy();
            }

            if (now - lastLook >= 2)
            {
                Native.ProcessorTime(out double free, out double all);
                work.Measure(free, all, now - lastLook);
                var power = SystemInformation.PowerStatus;
                lowBattery = power.PowerLineStatus == PowerLineStatus.Offline && power.BatteryLifePercent <= .2f;
                lastLook = now;
                calm = Settings.Calm;
            }

            if (laserLeft > 0)
            {
                laserLeft -= dt;
                if (MouseButtons != MouseButtons.None || menu.Visible) laserLeft = 0;
                if (laserLeft <= 0) dot.Hide(); else PointLaser();
            }

            string said = mind.Tick(dt, DateTime.Now, keyPresses, idle, SentAway || hidden, brain, second?.brain);
            keyPresses = 0;
            if (said != null) Say(said);
            if (mind.Present != null && yarn == null)
            {
                var p = mind.Present.Value;
                mind.Present = null;
                PutDown(p.What, p.Find);
            }

            if (mind.Focus.Running || mind.Focus.OnBreak) clockOff.Reset();           // that already ends with a break
            if (clockOff.Tick(dt, idle) && breaks && !SentAway)
            {
                brain.Meow(6);
                Say("Mew! You've been at it for a while. Time for a short break.");
            }

            if (updated && !pressed && !menu.Visible && !naming && !AppOpen) { Restart = true; Close(); }
            else if ((askedForUpdate || autoUpdate && now >= nextUpdateCheck) && !updated && !checking)
            {
                checking = true;
                askedForUpdate = false;
                nextUpdateCheck = now + 6 * 60 * 60;
                string exe = Application.ExecutablePath;
                var current = typeof(CatWindow).Assembly.GetName().Version;
                System.Threading.ThreadPool.QueueUserWorkItem(_ => { updated = Updater.Run(exe, current); checking = false; });
            }
        }

        string Title { get { return called == "" ? "Taskbar Kitty" : called; } }

        void AskReminder(int minutes)
        {
            string what = Question("Remind me", "What should I remind you of?", "", 100);
            if (what != null) mind.Reminders.Add(what, DateTime.UtcNow.AddMinutes(minutes));
        }

        string Question(string title, string question, string now, int longest)
        {
            if (naming) return null;
            naming = true;
            string answer = NameDialog.Ask(title, question, now, Icon, longest);
            naming = false;
            return IsDisposed ? null : answer;
        }

        void Say(string text, string opens = null)
        {
            link = opens;
            tray.ShowBalloonTip(10000, Title, text, ToolTipIcon.None);
        }

        /// <summary>Called on the first start after an update.</summary>
        public void TellWhatsNew()
        {
            string version = typeof(CatWindow).Assembly.GetName().Version.ToString(3);
            if (Settings.Announced == version) return;
            Settings.Announced = version;
            Say("Updated to " + version + ". Click here to see what's new.", "https://github.com/mokingcs/taskbarkitty/releases/tag/v" + version);
        }

        void Complain(string[] cats)
        {
            if (cats.Length > 0) Say("Some cats in your cats folder can't be used. " + string.Join(". ", cats) + ".", CatsFolder);
        }

        /// <summary>Somebody may have put a cat in the folder, or taken one out, since last time.</summary>
        void LookForCats()
        {
            try
            {
                var wrong = CatArt.FindCats(CatsFolder);
                if (wrong == null) return;
                cat = Settings.Cat; cat2 = Settings.SecondLook;
                Complain(wrong);
            }
            catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException) { }
        }

        void OpenCatsFolder()
        {
            try { CatArt.WriteTemplate(CatsFolder); Process.Start(CatsFolder); }
            catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException || e is System.ComponentModel.Win32Exception) { Say("I couldn't open the cats folder. " + e.Message); }
        }

        static void HideUntil(DateTime when)
        {
            Settings.HiddenUntil = hiddenUntil = when;
            if (when <= DateTime.Now) mind.Quiet.Skip(DateTime.Now);        // called back during quiet hours
        }

        void Throw(Toss what)
        {
            var at = Cursor.Position;
            yarn = new Yarn(at.X, at.Y - 20 * scale, what == Toss.Treat || what == Toss.Fish ? 0 : (at.X > brain.X ? 1 : -1) * 90 * scale, what);
            if (what != Toss.Treat && what != Toss.Fish) mind.Did(Deed.Played);
            ShowToy();
        }

        /// <summary>She puts something down next to her: a find, or her yarn when she wants to play.</summary>
        void PutDown(Toss what, int find)
        {
            var on = Screen.FromPoint(new Point((int)brain.X, (int)brain.Feet - 1)).Bounds;
            double middle = brain.X + CatArt.W * scale / 2.0, side = middle > on.Left + on.Width / 2 ? -1 : 1;
            yarn = new Yarn(middle + side * 32 * scale, brain.Feet - 14 * scale, what == Toss.Yarn ? side * 60 * scale : 0, what, find);
            ShowToy();
        }

        void ShowToy()
        {
            if (ball == null) ball = new ToyWindow();
            DrawToy();
            ball.Show();
        }

        void StartLaser()
        {
            laserLeft = 30;
            mind.Did(Deed.Played);
            if (dot == null) dot = new ToyWindow();
            PointLaser();
            dot.Show();
        }

        void PointLaser()
        {
            var at = Cursor.Position;
            dot.Draw(art.Render(Thing.Laser, 0, scale), scale, at.X, at.Y + (CatArt.CatH - CatArt.LaserY) * scale);
        }

        void DrawToy()
        {
            ball.Draw(art.Render(yarn, scale, scale), scale, yarn.X, yarn.Y);
        }

        void Invite(bool wanted)
        {
            if (wanted && second == null) { second = new CatWindow(this); second.Show(); }
            else if (!wanted && second != null) { second.Close(); second = null; }
        }

        double ScaleOn(Rectangle on) { return CatArt.Scale(size, Native.Zoom(on)); }

        static Hat Wear { get { return Worn(hat); } }
        static Hat Worn(int hat) { return hat == 0 ? Season.HatFor(DateTime.Now, born) : (Hat)(hat - 1); }

        void Draw(int w, int h)
        {
            int x = (int)Math.Round(brain.X), y = (int)Math.Round(brain.Feet) - h;
            uint[] px = art.Render(brain.Pose, brain.Time, brain.FaceLeft, Worn(first == null ? hat : hat2), scale, Who, mind.Weather.Wear);
            if (px == shown && x == shownX && y == shownY) return;      // the same picture in the same place
            shown = px; shownX = x; shownY = y;

            Native.Paint(Handle, px, w, h, x, y);
        }

        // ---- mouse: click to pet, drag to pick her up ----

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            pressed = true;
            pressedAt = lastMouse = Cursor.Position;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!pressed || dragging) return;
            var p = Cursor.Position;
            if (Math.Abs(p.X - pressedAt.X) + Math.Abs(p.Y - pressedAt.Y) < 5 * scale) return;
            dragging = true;
            lastMouse = p;
            throwX = throwY = 0;
            brain.PickUp();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left) Release(true);
            else if (e.Button == MouseButtons.Right && !dragging)
            {
                Native.SetForegroundWindow(Handle);          // so that clicking elsewhere closes the menu
                menu.Show(Cursor.Position, ToolStripDropDownDirection.AboveRight);
            }
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture) Release(false);
        }

        /// <summary>A click pets her, or answers what she asked.</summary>
        void Clicked()
        {
            brain.Pet();
            // Not from inside the click: the window with the question would keep her pressed.
            if (mind.Question != null) BeginInvoke((Action)(first ?? this).Reply);
        }

        void Reply()
        {
            while (mind.Question != null && !naming)
            {
                naming = true;
                int choice = NameDialog.Choose(Title, mind.Question, mind.Answers, Icon);
                naming = false;
                if (IsDisposed) return;
                mind.Answer(choice, DateTime.UtcNow);
                if (choice < 0) return;
            }
        }

        void Release(bool clicked)
        {
            if (dragging) brain.Drop(throwX, throwY, scale);
            else if (pressed && clicked) Clicked();
            pressed = dragging = false;
        }

        void Drag(double dt)
        {
            var p = Cursor.Position;
            if (dt > 0)
            {
                throwX = throwX * 0.6 + (p.X - lastMouse.X) / dt * 0.4;
                throwY = throwY * 0.6 + (p.Y - lastMouse.Y) / dt * 0.4;
            }
            lastMouse = p;
            brain.X = p.X - CatArt.W * scale / 2.0;          // held by the scruff
            brain.Feet = p.Y + (CatArt.CatH - 24) * scale;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); if (first == null) StudySound.Stop(); tray?.Dispose(); menu.Dispose(); window?.Dispose(); foreach (var v in visitors) v.Dispose(); ball?.Dispose(); dot?.Dispose(); if (first == null) bed?.Dispose(); second?.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
