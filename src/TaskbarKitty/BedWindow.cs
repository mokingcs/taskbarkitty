using System;
using System.Drawing;
using System.Windows.Forms;

namespace TaskbarKitty
{
    /// <summary>Her bed on the taskbar. Drag it to move it.</summary>
    sealed class BedWindow : ToyWindow
    {
        /// <summary>The middle of the bed, and the taskbar it is on.</summary>
        public Point At { get; set; }
        public event Action Moved;
        bool held;
        int grip;

        public BedWindow() { Text = "Taskbar Kitty bed"; Cursor = Cursors.SizeAll; }

        protected override int ExtraStyle { get { return 0; } }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_MOUSEACTIVATE) { m.Result = (IntPtr)Native.MA_NOACTIVATE; return; }
            base.WndProc(ref m);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            held = true;
            grip = At.X - Cursor.Position.X;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (held) At = new Point(Cursor.Position.X + grip, Cursor.Position.Y);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (Capture || !held) return;
            held = false;
            Moved?.Invoke();
        }

        /// <summary>Puts it on the taskbar of whatever screen it is over.</summary>
        public void Settle(uint[] px, double scale, Screen on, int floor)
        {
            int half = (int)(CatArt.W * scale / 2);
            At = new Point(Math.Max(on.Bounds.Left + half, Math.Min(on.Bounds.Right - half, At.X)), floor - 1);
            Draw(px, scale, At.X, floor);
        }
    }
}
