using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace TaskbarKitty
{
    static class Native
    {
        public const int WS_EX_TOPMOST = 0x8, WS_EX_TOOLWINDOW = 0x80, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x8000000;
        public const int WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3;

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLEND { public byte Op, Flags, Alpha, Format; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int index);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int max);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hgt, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("user32.dll")]
        static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref POINT pos, ref SIZE size, IntPtr src, ref POINT srcPos, int key, ref BLEND blend, int flags);

        /// <summary>The line the cat sits on, the screen it is on, and that screen's zoom (1 = 100%).</summary>
        public static int TaskbarTop(out Rectangle screen, out double zoom)
        {
            IntPtr bar = FindWindow("Shell_TrayWnd", null);
            if (bar == IntPtr.Zero || !GetWindowRect(bar, out RECT r))
            {
                // Explorer is restarting: use the bottom of the desktop until the taskbar is back.
                screen = Screen.PrimaryScreen.Bounds; zoom = 1;
                return Screen.PrimaryScreen.WorkingArea.Bottom;
            }
            var s = Screen.FromHandle(bar);
            screen = s.Bounds;
            zoom = Math.Max(96u, GetDpiForWindow(bar)) / 96.0;
            bool atBottom = r.Right - r.Left > r.Bottom - r.Top && r.Top > screen.Top + screen.Height / 2;
            return atBottom ? Math.Min(r.Top, screen.Bottom) : s.WorkingArea.Bottom;
        }

        /// <summary>True when a game or video fills the cat's screen. A maximised window does not count.</summary>
        public static bool FullscreenOn(Rectangle screen)
        {
            IntPtr h = GetForegroundWindow();
            if (h == IntPtr.Zero || !GetWindowRect(h, out RECT r)) return false;
            if (r.Left > screen.Left || r.Top > screen.Top || r.Right < screen.Right || r.Bottom < screen.Bottom) return false;
            const int GWL_STYLE = -16, WS_CAPTION = 0xC00000;
            if ((GetWindowLong(h, GWL_STYLE) & WS_CAPTION) == WS_CAPTION) return false;
            var cls = new StringBuilder(128);
            GetClassName(h, cls, cls.Capacity);
            switch (cls.ToString())
            {
                case "Progman": case "WorkerW": case "Shell_TrayWnd":               // desktop, taskbar
                case "Windows.UI.Core.CoreWindow": case "XamlExplorerHostIslandWindow": // Start, search, Alt+Tab
                    return false;
            }
            return true;
        }

        public static void KeepOnTop(IntPtr h)
        {
            const uint NOSIZE = 1, NOMOVE = 2, NOACTIVATE = 0x10, NOOWNERZORDER = 0x200;
            SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, NOSIZE | NOMOVE | NOACTIVATE | NOOWNERZORDER);
        }

        /// <summary>Shows a see-through picture as the window. Clicks on the clear parts go to whatever is behind.</summary>
        public static void Paint(IntPtr h, Bitmap bmp, int x, int y)
        {
            IntPtr screen = GetDC(IntPtr.Zero), mem = CreateCompatibleDC(screen), hbmp = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                hbmp = bmp.GetHbitmap(Color.FromArgb(0));
                old = SelectObject(mem, hbmp);
                var pos = new POINT { X = x, Y = y };
                var size = new SIZE { W = bmp.Width, H = bmp.Height };
                var zero = new POINT();
                var blend = new BLEND { Alpha = 255, Format = 1 };
                UpdateLayeredWindow(h, screen, ref pos, ref size, mem, ref zero, 0, ref blend, 2);
            }
            finally
            {
                if (hbmp != IntPtr.Zero) { SelectObject(mem, old); DeleteObject(hbmp); }
                DeleteDC(mem);
                ReleaseDC(IntPtr.Zero, screen);
            }
        }
    }
}
