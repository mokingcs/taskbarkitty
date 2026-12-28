using System;
using System.Collections.Generic;
using System.Linq;

namespace TaskbarKitty
{
    /// <summary>Everything she keeps in mind besides where to put her paws. The same on Windows and on the Mac.</summary>
    public sealed class Companion
    {
        public readonly Diary Diary;
        public readonly FocusTimer Focus;
        public readonly Reminders Reminders;
        public readonly QuietTimes Quiet;
        public readonly Weather Weather;
        public readonly TypingPace Typing = new TypingPace();
        readonly Action<string, string> set;
        readonly List<string> toSay = new List<string>();
        bool paws;
        string greeted;

        public Companion(Func<string, string> get, Action<string, string> set, Func<string, byte[]> download)
        {
            this.set = set;
            Diary = new Diary(get, set);
            Focus = new FocusTimer(get, set);
            Reminders = new Reminders(get, set);
            Quiet = new QuietTimes(get, set);
            Weather = new Weather(get, set, download);
            paws = get("Typing") != "0";
            greeted = get("Greeted");
        }

        /// <summary>She paws along with fast typing.</summary>
        public bool Paws { get { return paws; } set { paws = value; set("Typing", value ? "1" : "0"); } }

        /// <summary>Her hats in the order of the <see cref="Hat"/>s. The last ones only once she has earned them.</summary>
        public string[] Hats
        {
            get
            {
                var all = new[] { "By season", "No hat", "Winter", "Summer", "Autumn", "Witch", "Party", "Bow", "Crown" };
                return all.Take(Diary.Bond >= Diary.CrownAt ? 9 : Diary.Bond >= Diary.BowAt ? 8 : 7).ToArray();
            }
        }

        public void Did(Deed what)
        {
            string said = Diary.Note(what, DateTime.Now);
            if (said != null) toSay.Add(said);
        }

        /// <summary>Call this for every tick, before the cats' own.</summary>
        /// <param name="keys">How many keys were pressed since last time.</param>
        /// <param name="idle">Seconds since somebody touched the PC.</param>
        /// <param name="gone">She is out of sight.</param>
        /// <returns>Something to tell in a message, or null.</returns>
        public string Tick(double dt, DateTime now, int keys, double idle, bool gone, CatBrain cat, CatBrain friend)
        {
            Typing.Measure(paws ? keys : 0, dt);
            Diary.Tick(dt, now, !gone && cat.Asleep);

            string up = Focus.Tick(now.ToUniversalTime());
            if (up != null) { toSay.Add(up); cat.Wake(); friend?.Wake(); }
            string remind = Reminders.Tick(now.ToUniversalTime());
            if (remind != null) { toSay.Add(remind); cat.Meow(6); }
            string weather = Weather.Tick(dt);
            if (weather != null) toSay.Add(weather);

            foreach (var c in new[] { cat, friend })
            {
                if (c == null) continue;
                c.Fondness = Diary.Bond;
                c.Focus = Focus.Running;
                c.Typing = Typing.Fast;
            }

            // The first time you are there after five in the morning, once she knows you.
            if (now.Hour >= 5 && idle < 2 && !gone && Diary.Bond > 0 && !Focus.Running && greeted != Stamp(now) && cat.Greet())
                set("Greeted", greeted = Stamp(now));

            if (toSay.Count == 0) return null;
            string all = string.Join(Environment.NewLine, toSay);
            toSay.Clear();
            return all;
        }

        static string Stamp(DateTime day) { return day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); }

        /// <summary>A short reminder for in a menu.</summary>
        public static string Title(Reminders.Item item)
        {
            string what = item.What == "" ? "a reminder" : item.What.Length > 30 ? item.What.Substring(0, 29) + "…" : item.What;
            return "Cancel " + Reminders.When(item.At) + ": " + what;
        }
    }
}
