using System;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace TaskbarKitty
{
    /// <summary>
    /// A few stretches of work with breaks in between. It belongs to the timer with the same name, and moves on to the next one by itself.
    /// That next one gets the same name and start on every PC, so that it is one stretch wherever it was started.
    /// </summary>
    public sealed class Rounds
    {
        public const int Most = 8, LongestBreak = 60, ShortestWork = 5;
        public string Id = "";
        public int Round = 1, Of, Work, Break, Last;
        /// <summary>Stopped, or done.</summary>
        public bool Over;

        public bool More { get { return !Over && Round < Of; } }

        /// <returns>Null when these are no rounds.</returns>
        public static Rounds Make(int of, int work, int rest, int last)
        {
            bool good = of >= 1 && of <= Most && work >= 1 && work <= FocusTimer.Longest && rest >= 1 && rest <= LongestBreak && last >= 1 && last <= LongestBreak;
            return good ? new Rounds { Of = of, Work = work, Break = rest, Last = last } : null;
        }

        public Rounds Again() { return Make(Of, Work, Break, Last); }

        public override string ToString() { return string.Join(",", new[] { Id }.Concat(new[] { Round, Of, Work, Break, Last, Over ? 1 : 0 }.Select(n => n.ToString(CultureInfo.InvariantCulture)))); }

        public static Rounds Read(string text)
        {
            var p = text.Split(',');
            if (text.Length > 100 || p.Length != 7 || p[0].Length < 8 || p[0].Length > 20 || !p[0].All(ch => ch < 128 && char.IsLetterOrDigit(ch))) return null;
            var n = new long[6];
            for (int i = 0; i < 6; i++) if (!Records.Number(p[i + 1], out n[i]) || n[i] > FocusTimer.Longest) return null;
            var r = Make((int)n[1], (int)n[2], (int)n[3], (int)n[4]);
            if (r == null || n[0] < 1 || n[0] > n[1] || n[5] > 1) return null;
            r.Id = p[0]; r.Round = (int)n[0]; r.Over = n[5] == 1;
            return r;
        }

        /// <summary>The same name on every PC, for something that each of them works out.</summary>
        public static string Name(string from)
        {
            using (var sha = SHA256.Create()) return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(from)).Take(8).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }
    }
}
