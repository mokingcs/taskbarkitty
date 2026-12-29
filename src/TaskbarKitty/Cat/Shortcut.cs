using System;
using System.Collections.Generic;
using System.Linq;

namespace TaskbarKitty
{
    /// <summary>
    /// The keys that start and stop the timer from any program. Windows goes by the letter on the key and the Mac by the place of the key,
    /// so both are kept: "held,place,letter", as the page heard them.
    /// </summary>
    public sealed class Shortcut
    {
        public const int Ctrl = 1, Alt = 2, Shift = 4, Command = 8;

        public int Held { get; private set; }
        /// <summary>The key's number on Windows, which is also its letter or digit.</summary>
        public int Key { get; private set; }
        /// <summary>The key's number on a Mac, or -1.</summary>
        public int MacKey { get; private set; }
        string place;

        static readonly Dictionary<string, int> places = Places();

        static Dictionary<string, int> Places()
        {
            var all = new Dictionary<string, int> { ["Semicolon"] = 41 };           // where the M is on a French keyboard
            void Add(string names, params int[] keys) { var n = names.Split(' '); for (int i = 0; i < n.Length; i++) all.Add(n[i], keys[i]); }
            Add("KeyA KeyS KeyD KeyF KeyH KeyG KeyZ KeyX KeyC KeyV KeyB KeyQ KeyW KeyE KeyR KeyY KeyT KeyO KeyU KeyI KeyP KeyL KeyJ KeyK KeyN KeyM", 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 11, 12, 13, 14, 15, 16, 17, 31, 32, 34, 35, 37, 38, 40, 45, 46);
            Add("Digit1 Digit2 Digit3 Digit4 Digit6 Digit5 Digit9 Digit7 Digit8 Digit0", 18, 19, 20, 21, 22, 23, 25, 26, 28, 29);
            Add("F1 F2 F3 F4 F5 F6 F7 F8 F9 F10 F11 F12", 122, 120, 99, 118, 96, 97, 98, 100, 101, 109, 103, 111);
            return all;
        }

        /// <returns>Null when these keys can't be used: one that is typed with, or used in every program, must stay free.</returns>
        public static Shortcut Read(string kept, bool mac)
        {
            var p = (kept ?? "").Split(',');
            if (p.Length != 3 || !int.TryParse(p[0], out int held) || !int.TryParse(p[2], out int key) || held < 0 || held > (mac ? 15 : 7)) return null;
            bool f = key >= 112 && key <= 123;
            if (!f && !(key >= 'A' && key <= 'Z') && !(key >= '0' && key <= '9') || p[1].Length > 20 || !p[1].All(char.IsLetterOrDigit)) return null;
            int holding = new[] { Ctrl, Alt, Shift, Command }.Count(k => (held & k) != 0);
            if (holding < (f ? 1 : 2)) return null;
            int at = places.TryGetValue(p[1], out int n) ? n : -1;
            return mac && at < 0 ? null : new Shortcut { Held = held, Key = key, MacKey = at, place = p[1] };
        }

        public string Kept { get { return Held + "," + place + "," + Key; } }

        /// <summary>What it says in the window.</summary>
        public string Title(bool mac)
        {
            string key = Key >= 112 ? "F" + (Key - 111) : ((char)Key).ToString();
            var names = mac ? new[] { "\u2303", "\u2325", "\u21e7", "\u2318" } : new[] { "Ctrl + ", "Alt + ", "Shift + ", "" };
            return string.Concat(names.Where((n, i) => (Held & 1 << i) != 0)) + key;
        }
    }
}
