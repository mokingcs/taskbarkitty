using System;
using System.Collections.Generic;

namespace TaskbarKitty
{
    /// <summary>A flat stretch she can stand on: a taskbar, or the uncovered top of a window.</summary>
    public sealed class Ledge
    {
        /// <summary>Negative for a taskbar, the window handle for a window.</summary>
        public readonly long Id;
        /// <summary>Where the middle of the cat may be, and the height of the surface.</summary>
        public readonly double Left, Right, Y;
        /// <summary>The window's left edge, so that she can ride along when it moves.</summary>
        public readonly double Origin;
        /// <summary>The window's right and bottom edges, for climbing its sides.</summary>
        public readonly double End, Bottom;

        public Ledge(long id, double left, double right, double y, double origin = 0, double end = 0, double bottom = 0)
        {
            Id = id; Left = left; Right = right; Y = y; Origin = origin; End = end; Bottom = bottom;
        }
    }

    public struct Box
    {
        public long Id;
        public int Left, Top, Right, Bottom;
        /// <summary>Has a title bar, or belongs to Windows itself: covering a screen does not make it a video.</summary>
        public bool Framed;
    }

    public struct Monitor
    {
        public int Left, Top, Right;
        /// <summary>Top edge of the taskbar.</summary>
        public int Floor;
        /// <summary>How tall the cat is on this screen.</summary>
        public int CatHeight;
    }

    public static class Ledges
    {
        /// <summary>
        /// True while a video or game still fills the screen, whether or not it has the keyboard.
        /// </summary>
        /// <param name="windows">Front-most first.</param>
        public static bool Fullscreen(IList<Box> windows, int left, int top, int right, int bottom)
        {
            foreach (var w in windows)
            {
                if (!w.Framed && w.Left <= left && w.Top <= top && w.Right >= right && w.Bottom >= bottom) return true;
                // Something big in front of it: the video is out of sight. Small floating windows don't count.
                long wide = Math.Min(w.Right, right) - Math.Max(w.Left, left), high = Math.Min(w.Bottom, bottom) - Math.Max(w.Top, top);
                if (wide > 0 && high > 0 && wide * high > (long)(right - left) * (bottom - top) / 2) return false;
            }
            return false;
        }

        /// <param name="windows">Front-most first.</param>
        /// <param name="covered">Also count the parts of a window's top that are behind another window.</param>
        public static List<Ledge> Build(IList<Monitor> monitors, IList<Box> windows, bool covered = false)
        {
            var found = new List<Ledge>();
            for (int m = 0; m < monitors.Count; m++)
            {
                var s = monitors[m];
                found.Add(new Ledge(-(m + 1), s.Left, s.Right, s.Floor));
                for (int i = 0; i < windows.Count; i++)
                {
                    var w = windows[i];
                    // She needs headroom above the window, and it has to be higher than the taskbar.
                    if (w.Top - s.CatHeight < s.Top || w.Top >= s.Floor) continue;
                    var free = new List<(int L, int R)> { (Math.Max(w.Left, s.Left), Math.Min(w.Right, s.Right)) };
                    for (int j = 0; j < i && !covered; j++)
                    {
                        var over = windows[j];
                        if (over.Top > w.Top || over.Bottom <= w.Top) continue;
                        var left = new List<(int L, int R)>();
                        foreach (var (l, r) in free)
                        {
                            if (over.Left > l) left.Add((l, Math.Min(r, over.Left)));
                            if (over.Right < r) left.Add((Math.Max(l, over.Right), r));
                        }
                        free = left;
                    }
                    foreach (var (l, r) in free)
                        if (r > l) found.Add(new Ledge(w.Id, l, r, w.Top, w.Left, w.Right, w.Bottom));
                }
            }
            return found;
        }
    }
}
