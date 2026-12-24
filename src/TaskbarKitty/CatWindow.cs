using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TaskbarKitty
{
    sealed class CatWindow : Form
    {
        readonly CatArt art = new CatArt();
        readonly CatBrain brain = new CatBrain(new Random());
        readonly Timer timer = new Timer { Interval = 33 };
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly NotifyIcon tray;
        readonly ContextMenuStrip menu = new ContextMenuStrip();

        int coat = Settings.Coat, size = Settings.Size;
        double lastTick, lastOnTop;
        bool placed, hidden;

        Rectangle screen;
        int floor, scale = 2;
        uint[] shown;
        int shownX, shownY;
        (Pose, double, bool, int, int, int, bool, int) shownLook;

        bool pressed, dragging;
        Point pressedAt, lastMouse;
        double throwX, throwY;

        public CatWindow()
        {
            Text = "Taskbar Kitty";
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

            BuildMenu();
            tray = new NotifyIcon { Icon = Icon, Text = "Taskbar Kitty", ContextMenuStrip = menu, Visible = true };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) brain.Pet(); };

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

            floor = Native.TaskbarTop(out screen, out double zoom);
            scale = Math.Max(1, (int)Math.Round((size + 1) * zoom));
            int w = CatArt.W * scale, h = CatArt.H * scale;
            if (!placed) { placed = true; brain.X = screen.Left + screen.Width * 0.7; brain.Feet = floor; }

            if (dragging) Drag(dt);
            brain.Update(dt, floor, screen.Left, screen.Right - w, scale);

            bool hide = !dragging && Native.FullscreenOn(screen);
            if (hide != hidden) { hidden = hide; Visible = !hide; shown = null; }
            if (hidden) return;

            if (now - lastOnTop > 1 && !menu.Visible) { lastOnTop = now; Native.KeepOnTop(Handle); }
            Draw(w, h);
        }

        void Draw(int w, int h)
        {
            int x = (int)Math.Round(brain.X), y = (int)Math.Round(brain.Feet) - h;
            var mouse = Cursor.Position;
            int lookX = Look(mouse.X - (x + w / 2), w), lookY = Look(mouse.Y - (y + h - CatArt.CatH * scale / 2), CatArt.CatH * scale);
            // 12 pictures a second is enough for a cat, and keeps the app close to idle.
            double t = Math.Floor(brain.Time * 12) / 12;
            // Drawing fur is the expensive part, so only do it when the picture really changes.
            var look = (brain.Pose, t, brain.FaceLeft, lookX, lookY, coat, DateTime.Now.Month == 12, scale);
            bool same = shown != null && look.Equals(shownLook);
            if (same && x == shownX && y == shownY) return;
            uint[] px = same ? shown : art.Render(brain.Pose, t, brain.FaceLeft, lookX, lookY, Coat.All[coat], look.Item7, scale);
            if (shown != null && x == shownX && y == shownY && px.Length == shown.Length && px.SequenceEqual(shown)) { shownLook = look; return; }
            shown = px; shownX = x; shownY = y; shownLook = look;

            using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(unchecked((int[])(object)px), 0, data.Scan0, px.Length);       // 32-bit rows have no padding
                bmp.UnlockBits(data);
                Native.Paint(Handle, bmp, x, y);
            }
        }

        static int Look(int distance, int near) { return distance > near ? 1 : distance < -near ? -1 : 0; }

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
            menu.Items.Add("Pet her", null, (s, e) => brain.Pet());
            menu.Items.Add("Nap time", null, (s, e) => brain.Nap());
            menu.Items.Add("Go for a walk", null, (s, e) =>
            {
                double middle = screen.Left + screen.Width / 2.0;
                brain.WalkTo(brain.X > middle ? screen.Left + screen.Width * 0.15 : screen.Left + screen.Width * 0.75);
            });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Choices("Coat", Coat.All.Select(c => c.Name).ToArray(), () => coat, i => Settings.Coat = coat = i));
            menu.Items.Add(Choices("Size", new[] { "Small", "Normal", "Big" }, () => size, i => Settings.Size = size = i));
            var start = new ToolStripMenuItem("Start with Windows");
            start.Click += (s, e) => Settings.StartWithWindows = !Settings.StartWithWindows;
            menu.Items.Add(start);
            menu.Opening += (s, e) => start.Checked = Settings.StartWithWindows;
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit", null, (s, e) => Close());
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
            if (disposing) { timer.Dispose(); tray.Dispose(); menu.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
