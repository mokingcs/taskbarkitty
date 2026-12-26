using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace TaskbarKitty
{
    sealed class CatWindow : Form
    {
        readonly CatArt art = new CatArt();
        readonly CatBrain brain = new CatBrain(new Random());
        readonly Timer timer = new Timer { Interval = 33 };
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly NotifyIcon tray;           // only the first cat has one
        readonly CatWindow first;           // null for the first cat herself
        CatWindow second;
        readonly ContextMenuStrip menu = new ContextMenuStrip();

        // Shared by both cats, so the menu of either one changes both.
        static readonly string CatsFolder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TaskbarKitty", "cats");
        static readonly string[] badCats = CatArt.FindCats(CatsFolder);         // before Settings.Cat, which looks her up by name
        static int hat = Settings.Hat, size = Settings.Size, cat = Settings.Cat;
        static bool stay = Settings.StayOnTaskbar, pounce = Settings.Pounce, sounds = Settings.Sounds, breaks = Settings.BreakReminder, autoUpdate = Settings.AutoUpdate;

        static readonly DateTime born = Settings.Born;
        static DateTime hiddenUntil = Settings.HiddenUntil;
        static bool SentAway { get { return hiddenUntil > DateTime.Now; } }

        static Yarn yarn;
        static double laserLeft;            // seconds until the laser pointer switches itself off
        ToyWindow ball, dot;
        static BedWindow bed;               // null when it is put away
        readonly BreakClock clockOff = new BreakClock();
        double nextUpdateCheck = 30, lastLook;
        static readonly Workload work = new Workload();
        static bool lowBattery;
        string link;                        // what a click on her last message opens
        volatile bool updated, checking;
        /// <summary>A newer exe is in place: start it once this one has gone.</summary>
        public bool Restart { get; private set; }

        /// <summary>Which cat this one is: the second is the next along.</summary>
        int Who { get { return first == null ? cat : (cat + 1) % CatArt.Cats.Length; } }
        double lastTick, lastOnTop;
        bool placed, hidden;
        string called;                      // her own name, or empty
        static bool naming;
        Pose heard;                         // the pose she last made a sound for
        static System.Media.SoundPlayer voice;

        Rectangle screen;
        int scale = 2;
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
            BuildMenu();
            if (first == null)
            {
                tray = new NotifyIcon { Icon = Icon, Text = Title, ContextMenuStrip = menu, Visible = true };
                tray.MouseClick += (s, e) => { if (e.Button != MouseButtons.Left) return; if (SentAway) HideUntil(DateTime.MinValue); else brain.Pet(); };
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
            base.WndProc(ref m);
        }

        void Tick()
        {
            double now = clock.Elapsed.TotalSeconds;
            double dt = Math.Min(0.1, now - lastTick);      // no giant leap after the laptop wakes up
            lastTick = now;

            if (!placed)
            {
                placed = true;
                var main = Screen.PrimaryScreen;
                brain.X = main.Bounds.Left + main.Bounds.Width * (first == null ? 0.7 : 0.3);
                brain.Feet = Native.TaskbarTop(main);
            }

            screen = Screen.FromPoint(new Point((int)brain.X + CatArt.W * scale / 2, (int)brain.Feet - 1)).Bounds;
            scale = ScaleOn(screen);
            int w = CatArt.W * scale, h = CatArt.H * scale;

            if (dragging) Drag(dt);
            var monitors = Screen.AllScreens.Select(s => new Monitor
            {
                Left = s.Bounds.Left, Top = s.Bounds.Top, Right = s.Bounds.Right,
                Floor = Native.TaskbarTop(s), CatHeight = CatArt.CatH * ScaleOn(s.Bounds),
            }).ToList();
            var windows = Native.Windows();
            var climbable = stay ? new System.Collections.Generic.List<Box>() : windows;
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
            brain.BedTaken = other != null && other.brain.Pose == Pose.Nest;
            brain.Toy = yarn;
            brain.LaserX = laserLeft > 0 ? cursor.X : double.NaN;
            brain.Update(dt, ledges, scale);

            bool hide = SentAway || !dragging && FullscreenOn(screen, windows);
            if (first == null && yarn != null) ball.Visible = !hide && !(yarn.Food && (brain.Pose == Pose.Eat || second != null && second.brain.Pose == Pose.Eat));      // she has it in her paws
            if (first == null && laserLeft > 0) dot.Visible = !hide;
            Speak(hide);
            if (hide != hidden) { hidden = hide; Visible = !hide; shown = null; }
            if (hidden) return;

            if (now - lastOnTop > 1 && !menu.Visible) { lastOnTop = now; Native.KeepOnTop(Handle); }
            Draw(w, h);
        }

        /// <summary>Meows and purrs as she starts to, and stops purring when she does.</summary>
        void Speak(bool quiet)
        {
            if (brain.Pose == heard) return;
            bool purred = heard == Pose.Happy;
            heard = brain.Pose;
            if (purred) voice?.Stop();
            if (!sounds || quiet || heard != Pose.Meow && heard != Pose.Happy) return;
            voice?.Dispose();
            voice = new System.Media.SoundPlayer(new System.IO.MemoryStream(heard == Pose.Meow ? Sounds.Meow() : Sounds.Purr()));
            voice.Play();
        }

        static bool FullscreenOn(Rectangle on, System.Collections.Generic.List<Box> windows)
        {
            return Native.FullscreenOn(on) || Ledges.Fullscreen(windows, on.Left, on.Top, on.Right, on.Bottom);
        }

        /// <param name="at">Null puts it away.</param>
        static void PutBed(Point? at)
        {
            Settings.Bed = at;
            if (at == null) { bed?.Dispose(); bed = null; return; }
            bed = new BedWindow { At = at.Value };
            bed.Moved += () => Settings.Bed = bed.At;
        }

        /// <summary>The things only one of the two cats needs to look after.</summary>
        void Chores(double dt, double now, double idle, System.Collections.Generic.List<Ledge> ledges, System.Collections.Generic.List<Box> windows)
        {
            if (bed != null)
            {
                var on = Screen.FromPoint(bed.At);
                int zoom = ScaleOn(on.Bounds);
                bed.Settle(art.Render(Thing.Bed, 0, zoom), zoom, on, Native.TaskbarTop(on));
                // While she lies in it, the bed is part of her own picture.
                bool used = !hidden && brain.Pose == Pose.Nest || second != null && !second.hidden && second.brain.Pose == Pose.Nest;
                bed.Visible = !SentAway && !used && !FullscreenOn(on.Bounds, windows);
            }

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
            }

            if (laserLeft > 0)
            {
                laserLeft -= dt;
                if (MouseButtons != MouseButtons.None || menu.Visible) laserLeft = 0;
                if (laserLeft <= 0) dot.Hide(); else PointLaser();
            }

            if (clockOff.Tick(dt, idle) && breaks && !SentAway)
            {
                brain.Meow(6);
                Say("Mew! You've been at it for a while. Time for a short break.");
            }

            if (updated && !pressed && !menu.Visible && !naming) { Restart = true; Close(); }
            else if (autoUpdate && !updated && !checking && now >= nextUpdateCheck)
            {
                checking = true;
                nextUpdateCheck = now + 6 * 60 * 60;
                string exe = Application.ExecutablePath;
                var current = typeof(CatWindow).Assembly.GetName().Version;
                System.Threading.ThreadPool.QueueUserWorkItem(_ => { updated = Updater.Run(exe, current); checking = false; });
            }
        }

        string Title { get { return called == "" ? "Taskbar Kitty" : called; } }

        void Rename()
        {
            if (naming) return;
            naming = true;
            string name = NameDialog.Ask(called, Icon);
            naming = false;
            if (name == null || IsDisposed) return;
            called = name;
            if (first == null) { Settings.Name = name; tray.Text = Title; }
            else Settings.SecondName = name;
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
                cat = Settings.Cat;
                Complain(wrong);
            }
            catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException) { }
        }

        void OpenCatsFolder()
        {
            try { CatArt.WriteTemplate(CatsFolder); Process.Start(CatsFolder); }
            catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException || e is System.ComponentModel.Win32Exception) { Say("I couldn't open the cats folder. " + e.Message); }
        }

        static void HideUntil(DateTime when) { Settings.HiddenUntil = hiddenUntil = when; }

        void Throw(bool food)
        {
            var at = Cursor.Position;
            yarn = new Yarn(at.X, at.Y - 20 * scale, food ? 0 : (at.X > brain.X ? 1 : -1) * 90 * scale, food);
            if (ball == null) ball = new ToyWindow();
            DrawToy();
            ball.Show();
        }

        void StartLaser()
        {
            laserLeft = 30;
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
            ball.Draw(yarn.Food ? art.Render(Thing.Treat, yarn.Bites, scale) : art.Render(Thing.Yarn, (int)(yarn.X / scale / 1.5), scale), scale, yarn.X, yarn.Y);
        }

        void Invite(bool wanted)
        {
            if (wanted && second == null) { second = new CatWindow(this); second.Show(); }
            else if (!wanted && second != null) { second.Close(); second = null; }
        }

        int ScaleOn(Rectangle on) { return Math.Max(1, (int)Math.Round((size + 1) * Native.Zoom(on))); }

        void Draw(int w, int h)
        {
            int x = (int)Math.Round(brain.X), y = (int)Math.Round(brain.Feet) - h;
            Hat wear = hat == 0 ? Season.HatFor(DateTime.Now, born) : (Hat)(hat - 1);
            uint[] px = art.Render(brain.Pose, brain.Time, brain.FaceLeft, wear, scale, Who);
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

        void Release(bool clicked)
        {
            if (dragging) brain.Drop(throwX, throwY, scale);
            else if (pressed && clicked) brain.Pet();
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

        // ---- menu ----

        void BuildMenu()
        {
            var pet = menu.Items.Add("Pet her", null, (s, e) => brain.Pet());
            menu.Opening += (s, e) => pet.Text = "Pet " + (called == "" ? "her" : called.Replace("&", "&&"));
            menu.Items.Add("Short nap", null, (s, e) => brain.Nap(false, scale));
            menu.Items.Add("Long nap", null, (s, e) => brain.Nap(true, scale));
            menu.Items.Add("Meow", null, (s, e) => brain.Meow());
            menu.Items.Add("Throw yarn", null, (s, e) => (first ?? this).Throw(false));
            menu.Items.Add("Laser pointer", null, (s, e) => (first ?? this).StartLaser());
            menu.Items.Add("Give a treat", null, (s, e) => (first ?? this).Throw(true));
            menu.Items.Add("Go for a walk", null, (s, e) =>
            {
                // Towards the far end of the whole desktop, across every screen on the way.
                var desk = SystemInformation.VirtualScreen;
                double middle = desk.Left + desk.Width / 2.0;
                brain.WalkTo(desk.Left + desk.Width * (brain.X > middle ? 0.15 : 0.75));
            });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Choices("Hat", new[] { "By season", "No hat", "Winter", "Summer", "Autumn", "Witch", "Party" }, () => hat, i => Settings.Hat = hat = i));
            menu.Items.Add(Choices("Size", new[] { "Small", "Normal", "Big" }, () => size, i => Settings.Size = size = i));
            var cats = new ToolStripMenuItem("Cat");
            menu.Items.Add(cats);
            menu.Opening += (s, e) =>
            {
                (first ?? this).LookForCats();
                while (cats.DropDownItems.Count > 0) cats.DropDownItems[0].Dispose();
                for (int i = 0; i < CatArt.Cats.Length; i++)
                {
                    int n = i;
                    cats.DropDownItems.Add(new ToolStripMenuItem(CatArt.Cats[i].Replace("&", "&&"), null, (s2, e2) => Settings.Cat = cat = n) { Checked = i == cat });
                }
                cats.DropDownItems.Add(new ToolStripSeparator());
                cats.DropDownItems.Add("Open cats folder", null, (s2, e2) => (first ?? this).OpenCatsFolder());
            };
            menu.Items.Add("Name her...", null, (s, e) => Rename());
            var owner = first ?? this;
            Toggle("Second cat", () => Settings.SecondCat, on =>
            {
                Settings.SecondCat = on;
                // Not from inside the click: sending her home closes the menu that was clicked.
                owner.BeginInvoke((Action)(() => owner.Invite(on)));
            });
            Toggle("Bed", () => bed != null, on => PutBed(on ? new Point((int)brain.X + CatArt.W * scale / 2, (int)brain.Feet - 1) : (Point?)null));
            Toggle("Stay on the taskbar", () => stay, on => Settings.StayOnTaskbar = stay = on);
            Toggle("Pounce on the mouse", () => pounce, on => Settings.Pounce = pounce = on);
            Toggle("Sounds", () => sounds, on => Settings.Sounds = sounds = on);
            Toggle("Break reminder", () => breaks, on => Settings.BreakReminder = breaks = on);
            Toggle("Update automatically", () => autoUpdate, on => Settings.AutoUpdate = autoUpdate = on);
            var start = new ToolStripMenuItem("Start with Windows");
            start.Click += (s, e) => Settings.StartWithWindows = !Settings.StartWithWindows;
            menu.Items.Add(start);
            menu.Opening += (s, e) => start.Checked = Settings.StartWithWindows;
            menu.Items.Add(new ToolStripSeparator());
            var away = new ToolStripMenuItem("Hide");
            away.DropDownItems.Add("For an hour", null, (s, e) => HideUntil(DateTime.Now.AddHours(1)));
            // "Tomorrow" is six in the morning, so that a late night doesn't end it at once.
            away.DropDownItems.Add("Until tomorrow", null, (s, e) => HideUntil(DateTime.Now.AddHours(-6).Date.AddHours(30)));
            menu.Items.Add(away);
            var back = menu.Items.Add("Come back", null, (s, e) => HideUntil(DateTime.MinValue));
            menu.Opening += (s, e) => { away.Visible = !SentAway; back.Visible = SentAway; };
            menu.Items.Add("Quit", null, (s, e) => (first ?? this).Close());
        }

        void Toggle(string title, Func<bool> get, Action<bool> set)
        {
            var item = new ToolStripMenuItem(title);
            item.Click += (s, e) => set(!get());
            menu.Items.Add(item);
            menu.Opening += (s, e) => item.Checked = get();
        }

        static ToolStripMenuItem Choices(string title, string[] names, Func<int> get, Action<int> set)
        {
            var parent = new ToolStripMenuItem(title);
            for (int i = 0; i < names.Length; i++)
            {
                int n = i;
                parent.DropDownItems.Add(names[i], null, (s, e) => set(n));
            }
            parent.DropDownOpening += (s, e) =>
            {
                for (int i = 0; i < names.Length; i++) ((ToolStripMenuItem)parent.DropDownItems[i]).Checked = i == get();
            };
            return parent;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); tray?.Dispose(); menu.Dispose(); ball?.Dispose(); dot?.Dispose(); if (first == null) bed?.Dispose(); second?.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
