using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TaskbarKitty
{
    /// <summary>
    /// Looking after her, for who wants to: she gets hungry, bored and cuddly, and has three wishes a day. Off until you switch it on.
    /// It only goes down while you are at the PC and not studying, and nothing is ever lost by it: no need for a bad conscience.
    /// </summary>
    public sealed class Care
    {
        public static readonly string[] Needs = { "Food", "Fun", "Cuddles" };
        /// <summary>Hours at the PC from full to empty.</summary>
        static readonly double[] Lasts = { 5, 4, 3 };
        static readonly string[] Asks = { "My tummy is rumbling. Is there a treat?", "I'm a bit bored. Shall we play?", "I could do with a cuddle." };
        const double Low = .25, Fine = .5, Apart = 20 * 60;

        readonly Action<string, string> set;
        readonly double[] full = { .7, .7, .7 };
        readonly bool[] asked = new bool[3];
        double unsaved, quiet;
        bool on;
        string sent;                    // the day you last gave a friend a treat

        public Care(Func<string, string> get, Action<string, string> set)
        {
            this.set = set;
            on = get("Care") == "1"; sent = get("Sent");
            var p = get("Needs").Split(',');
            if (p.Length == 3) for (int i = 0; i < 3; i++) if (Records.Number(p[i], out long n) && n <= 1000) full[i] = n / 1000.0;
            for (int i = 0; i < 3; i++) asked[i] = full[i] < Low;           // she said so before the restart
        }

        public bool On { get { return on; } set { on = value; set("Care", value ? "1" : "0"); } }

        /// <summary>How full each of the <see cref="Needs"/> is, from 0 to 100.</summary>
        public int[] Full { get { return full.Select(f => (int)Math.Round(f * 100)).ToArray(); } }

        /// <param name="calm">She doesn't play then, and so doesn't miss it.</param>
        public string Mood(bool calm)
        {
            double least = full.Where((f, i) => !calm || i != 1).Min();
            return least >= .6 ? "Happy as can be" : least >= Low ? "Doing fine" : "Would like some attention";
        }

        public void Note(Deed what)
        {
            if (what == Deed.Ate) { More(0, .4); More(2, .05); }
            else if (what == Deed.Feasted) { More(0, 1); More(2, .2); }
            else if (what == Deed.Played) More(1, .4);
            else if (what == Deed.Petted) More(2, .2);
            else return;
            Save();
        }

        void More(int need, double much) { full[need] = Math.Min(1, full[need] + much); if (full[need] >= Fine) asked[need] = false; }

        void Save() { unsaved = 0; set("Needs", string.Join(",", full.Select(f => ((int)Math.Round(f * 1000)).ToString(CultureInfo.InvariantCulture)))); }

        /// <param name="there">You are at the PC, can see her, and are not studying.</param>
        /// <returns>What she asks for, or null. Once for each need, until it was met.</returns>
        public string Tick(double dt, bool there, bool calm, bool silent)
        {
            if (!on || !there) return null;
            quiet -= dt; unsaved += dt;
            for (int i = 0; i < 3; i++) if (!calm || i != 1) full[i] = Math.Max(0, full[i] - dt / (Lasts[i] * 3600));
            if (unsaved >= 60) Save();
            if (silent || quiet > 0) return null;
            for (int i = 0; i < 3; i++)
                if (full[i] < Low && !asked[i] && (!calm || i != 1)) { asked[i] = true; quiet = Apart; return Asks[i]; }
            return null;
        }

        // ---- three wishes a day ----

        public sealed class Wish { public string Text; public int Have, Of; public bool Done { get { return Have >= Of; } } }

        public void SentTreat(DateTime today) { set("Sent", sent = Records.Day(today)); }

        /// <summary>The name of what she finds when they all came true: the same on every PC, so it comes once.</summary>
        public static string Reward(DateTime today) { return Rounds.Name("wishes " + Records.Day(today)); }

        /// <param name="studied">Minutes today.</param>
        /// <param name="friends">There is somebody to send a treat to.</param>
        public List<Wish> Wishes(DateTime today, Diary diary, int studied, bool friends, bool calm)
        {
            int n = (int)(today.Date - new DateTime(2020, 1, 1)).TotalDays;
            var wishes = new List<Wish>
            {
                n % 2 == 0 ? new Wish { Text = "Pet me 5 times", Have = diary.Pets, Of = 5 } : new Wish { Text = "Give me 2 treats", Have = diary.Treats, Of = 2 },
                !calm ? new Wish { Text = n % 4 < 2 ? "Play with me" : "Play with me twice", Have = diary.Games, Of = n % 4 < 2 ? 1 : 2 }
                    : n % 2 == 0 ? new Wish { Text = "Give me a treat", Have = diary.Treats, Of = 1 } : new Wish { Text = "Pet me 3 times", Have = diary.Pets, Of = 3 },
                friends && n % 3 == 0 ? new Wish { Text = "Send a friend a treat", Have = sent == Records.Day(today) ? 1 : 0, Of = 1 } : new Wish { Text = "Study for 25 minutes", Have = studied, Of = 25 },
            };
            foreach (var w in wishes) w.Have = Math.Min(w.Have, w.Of);
            return wishes;
        }
    }

    /// <summary>What you and your friends did for each other. Counted in the journal, so it is the same on all your PCs.</summary>
    public sealed class Buddies
    {
        static readonly int[] Steps = { 0, 3, 15, 40 };
        static readonly string[] Names = { "New friends", "Pals", "Good friends", "Best friends" };

        readonly Journal journal;
        public Buddies(Journal journal) { this.journal = journal; }

        // A name on the server has small letters, digits and dashes, and a record can't have a dash.
        static string Key(string what, string login) { return what + login.Replace('-', 'D'); }

        // Asked for many times a second while the page is open, so it is only added up again when something changed.
        readonly Dictionary<string, int> sums = new Dictionary<string, int>();
        int read = -1;
        int Total(string name)
        {
            if (read != journal.Version) { sums.Clear(); read = journal.Version; }
            return sums.TryGetValue(name, out int n) ? n : sums[name] = journal.Total(name);
        }

        public int Gave(string login) { return Total(Key("gave", login)); }
        public int Got(string login) { return Total(Key("got", login)); }
        /// <summary>How often you finished a session together.</summary>
        public int With(string login) { return Total(Key("with", login)); }

        public int GaveAll { get { return All("gave"); } }
        public int GotAll { get { return All("got"); } }
        int All(string what) { return (int)Math.Min(int.MaxValue, journal.Kind("c").Where(p => p.Key.Split('/')[2].StartsWith(what, StringComparison.Ordinal)).Sum(p => Records.Number(p.Value, out long n) ? Math.Min(n, int.MaxValue) : 0)); }

        /// <summary>Both of you add to it, and a session together counts for three treats.</summary>
        public int Points(string login) { return Gave(login) + Got(login) + 3 * With(login); }
        public int Level(string login) { int p = Points(login); return Steps.Count(s => p >= s) - 1; }
        public string Bond(string login) { return Names[Level(login)]; }
        /// <summary>The points where this step began, and where the next one does, or 0 after the last.</summary>
        public int[] Step(string login) { int l = Level(login); return new[] { Steps[l], l + 1 < Steps.Length ? Steps[l + 1] : 0 }; }

        /// <param name="what">"gave", "got" or "with".</param>
        /// <returns>Something to say when it made you closer, or null.</returns>
        public string Note(string what, string login)
        {
            if (!login.All(ch => ch >= 'a' && ch <= 'z' || ch >= '0' && ch <= '9' || ch == '-')) return null;      // not from a server of ours
            int before = Level(login);
            journal.Add(Key(what, login), 1);
            return Level(login) == before ? null : "You and " + new Friend { Login = login }.Name + " are " + Bond(login).ToLowerInvariant() + " now!";
        }
    }
}
