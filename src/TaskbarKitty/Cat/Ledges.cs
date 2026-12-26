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
        /// <param name="windows">Front-most first.</param>
        public static List<Ledge> Build(IList<Monitor> monitors, IList<Box> windows)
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
                    for (int j = 0; j < i; j++)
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
