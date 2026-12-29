using System;
using System.Collections.Generic;

namespace TaskbarKitty
{
    /// <summary>Draws the cats for the page on a phone, each one only once.</summary>
    static class Portrait
    {
        const int Scale = 8;
        static readonly CatArt art = new();
        static readonly Dictionary<(int, Hat, bool), byte[]> drawn = new();

        /// <param name="look">A coat or a hat that isn't known here gives the tabby, or no hat.</param>
        public static byte[] Of(string look, int hat, bool asleep)
        {
            var key = (CatArt.Look(look), Enum.IsDefined((Hat)hat) ? (Hat)hat : Hat.None, asleep);
            lock (drawn)
            {
                if (drawn.TryGetValue(key, out var png)) return png;
                // Curled up in the basket, and at a moment when both her Zs can be seen.
                return drawn[key] = Picture.Cut(art.Render(asleep ? Pose.Nest : Pose.Sit, asleep ? 5.3 : 1, false, key.Item2, Scale, key.Item1), Scale);
            }
        }
    }
}
