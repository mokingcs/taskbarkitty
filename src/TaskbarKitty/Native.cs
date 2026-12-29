using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace TaskbarKitty
{
    static class Native
    {
        public const int WS_EX_TOPMOST = 0x8, WS_EX_TOOLWINDOW = 0x80, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x8000000;
        public const int WM_MOUSEACTIVATE = 0x21, WM_HOTKEY = 0x312, MA_NOACTIVATE = 3;

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLEND { public byte Op, Flags, Alpha, Format; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr h, int id, int held, int key);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, int message, IntPtr a, IntPtr b);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(int what, int a, out int value, int save);

        /// <summary>Settings > Accessibility > Visual effects > Animation effects is off.</summary>
        public static bool LessMotion { get { const int ANIMATIONS = 0x1042; return SystemParametersInfo(ANIMATIONS, 0, out int on, 0) && on == 0; } }

        [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int process);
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

        delegate bool WindowVisitor(IntPtr h, IntPtr arg);
        [DllImport("user32.dll")] static extern bool EnumWindows(WindowVisitor visit, IntPtr arg);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT p, int flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);

        /// <summary>Rounded corners like Windows' own menus. Windows 10 doesn't have them and says no.</summary>
        public static void RoundCorners(IntPtr h)
        {
            const int CORNERS = 33;
            int round = 2;
            DwmSetWindowAttribute(h, CORNERS, ref round, sizeof(int));
        }

        static readonly uint OwnProcess = (uint)Process.GetCurrentProcess().Id;

        [StructLayout(LayoutKind.Sequential)] struct LASTINPUT { public int Size; public uint Tick; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUT info);

        /// <summary>Seconds since the last key press or mouse movement.</summary>
        public static double IdleSeconds()
        {
            var info = new LASTINPUT { Size = Marshal.SizeOf(typeof(LASTINPUT)) };
            return GetLastInputInfo(ref info) ? unchecked((uint)Environment.TickCount - info.Tick) / 1000.0 : 0;
        }

        static uint lastInput;
        static Point lastMouse;
        static bool halfway;

        /// <summary>
        /// How many keys were pressed since last time, more or less. Windows only tells when something last happened, so this counts the
        /// times that wasn't the mouse moving or clicking, and never learns which key it was. Turning the wheel counts too.
        /// </summary>
        public static int KeyPresses()
        {
            var info = new LASTINPUT { Size = Marshal.SizeOf(typeof(LASTINPUT)) };
            var mouse = Cursor.Position;
            if (!GetLastInputInfo(ref info)) return 0;
            bool key = info.Tick != lastInput && mouse == lastMouse && Control.MouseButtons == MouseButtons.None;
            lastInput = info.Tick; lastMouse = mouse;
            if (!key) return 0;
            halfway = !halfway;                 // a key goes down and comes up again
            return halfway ? 0 : 1;
        }

        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

        /// <summary>How long the processors have been idle, and how long they have been running at all.</summary>
        public static void ProcessorTime(out double idle, out double all)
        {
            GetSystemTimes(out long i, out long k, out long u);
            idle = i; all = (double)k + u;          // the kernel's time includes the idle time
        }

        /// <summary>A screen's zoom (1 = 100%).</summary>
        public static double Zoom(Rectangle screen)
        {
            var middle = new POINT { X = screen.Left + screen.Width / 2, Y = screen.Top + screen.Height / 2 };
            return GetDpiForMonitor(MonitorFromPoint(middle, 2), 0, out uint dpi, out _) == 0 ? Math.Max(96u, dpi) / 96.0 : 1;
        }

        /// <summary>The line the cat sits on at the bottom of a screen: its taskbar, if it has one there.</summary>
        public static int TaskbarTop(Screen s)
        {
            var bars = new List<IntPtr> { FindWindow("Shell_TrayWnd", null) };
            for (IntPtr b = IntPtr.Zero; (b = FindWindowEx(IntPtr.Zero, b, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero;) bars.Add(b);
            var screen = s.Bounds;
            foreach (var bar in bars)
            {
                if (bar == IntPtr.Zero || !GetWindowRect(bar, out RECT r) || Screen.FromHandle(bar).DeviceName != s.DeviceName) continue;
                bool atBottom = r.Right - r.Left > r.Bottom - r.Top && r.Top > screen.Top + screen.Height / 2;
                if (atBottom) return Math.Min(r.Top, screen.Bottom);
            }
            return s.WorkingArea.Bottom;
        }

        /// <summary>The ordinary windows on the desktop, front-most first.</summary>
        public static List<Box> Windows()
        {
            var found = new List<Box>();
            var cls = new StringBuilder(128);
            EnumWindows((h, _) =>
            {
                const int GWL_EXSTYLE = -20, WS_EX_TRANSPARENT = 0x20, FRAME_BOUNDS = 9, CLOAKED = 14;
                if (!IsWindowVisible(h) || IsIconic(h)) return true;
                // Overlays and tooltips are neither something to sit on nor something that hides a window.
                if ((GetWindowLong(h, GWL_EXSTYLE) & (WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE)) != 0) return true;
                if (DwmGetWindowAttribute(h, CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;
                GetWindowThreadProcessId(h, out uint pid);
                if (pid == OwnProcess) return true;
                GetClassName(h, cls, cls.Capacity);
                switch (cls.ToString())
                {
                    case "Progman": case "WorkerW": case "Shell_TrayWnd": case "Shell_SecondaryTrayWnd": return true;
                }
                // The visible frame: GetWindowRect also counts the invisible resize border.
                if (DwmGetWindowAttribute(h, FRAME_BOUNDS, out RECT r, Marshal.SizeOf(typeof(RECT))) != 0) return true;
                const int GWL_STYLE = -16, WS_CAPTION = 0xC00000;
                string name = cls.ToString();
                bool framed = (GetWindowLong(h, GWL_STYLE) & WS_CAPTION) == WS_CAPTION
                              || name == "Windows.UI.Core.CoreWindow" || name == "XamlExplorerHostIslandWindow";     // Start, search, Alt+Tab
                found.Add(new Box { Id = h.ToInt64(), Left = r.Left, Top = r.Top, Right = r.Right, Bottom = r.Bottom, Framed = framed });
                return true;
            }, IntPtr.Zero);
            return found;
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

        /// <summary>Shows ARGB pixels as the window.</summary>
        public static void Paint(IntPtr h, uint[] px, int width, int height, int x, int y)
        {
            using (var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb))
            {
                var data = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(unchecked((int[])(object)px), 0, data.Scan0, px.Length);       // 32-bit rows have no padding
                bmp.UnlockBits(data);
                Paint(h, bmp, x, y);
            }
        }

        /// <summary>Shows a see-through picture as the window. Clicks on the clear parts go to whatever is behind.</summary>
        static void Paint(IntPtr h, Bitmap bmp, int x, int y)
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
