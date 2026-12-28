using System.Windows.Forms;

namespace TaskbarKitty
{
    /// <summary>One of her things on screen. Clicks go straight through it.</summary>
    class ToyWindow : Form
    {
        uint[] shown;
        int shownX, shownY;

        public ToyWindow()
        {
            Text = "Taskbar Kitty toy";
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected virtual int ExtraStyle { get { const int clickThrough = 0x20; return clickThrough; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var p = base.CreateParams;
                p.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | ExtraStyle;
                return p;
            }
        }

        /// <summary>Shows a picture with the middle of its bottom edge at a point.</summary>
        public void Draw(uint[] px, double scale, double middle, double bottom)
        {
            int w = (int)(CatArt.W * scale), h = (int)(CatArt.H * scale), x = (int)middle - w / 2, y = (int)bottom - h;
            if (px == shown && x == shownX && y == shownY) return;
            shown = px; shownX = x; shownY = y;
            Native.Paint(Handle, px, w, h, x, y);
        }
    }

    /// <summary>A friend's cat, asleep on your taskbar. It tells whose it is.</summary>
    sealed class VisitorWindow : ToyWindow
    {
        readonly ToolTip tip = new ToolTip { ShowAlways = true, InitialDelay = 300 };
        string says;
        public event System.Action Clicked;

        public VisitorWindow() { Text = "Taskbar Kitty visitor"; Cursor = Cursors.Hand; }

        protected override int ExtraStyle { get { return 0; } }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_MOUSEACTIVATE) { m.Result = (System.IntPtr)Native.MA_NOACTIVATE; return; }
            base.WndProc(ref m);
        }

        protected override void OnMouseClick(MouseEventArgs e) { base.OnMouseClick(e); if (e.Button == MouseButtons.Left) Clicked?.Invoke(); }

        public void Say(string text) { if (says == text) return; says = text; tip.SetToolTip(this, text.Replace("&", "&&")); }

        protected override void Dispose(bool disposing) { if (disposing) tip.Dispose(); base.Dispose(disposing); }
    }
}
