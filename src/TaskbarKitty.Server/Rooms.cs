using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace TaskbarKitty
{
    /// <summary>
    /// What everybody on this server sees of each other: a cat, whether it is studying, and for how long. Never what somebody wants to finish.
    /// Also passes on treats and nudges, and one person's timer between their own PCs. Kept in a small file for each person.
    /// </summary>
    public sealed class Rooms
    {
        static readonly TimeSpan Gone = TimeSpan.FromMinutes(5), BetweenTreats = TimeSpan.FromMinutes(10), BetweenNudges = TimeSpan.FromHours(1), KeepTreat = TimeSpan.FromDays(7);
        const int MostGifts = 20;

        sealed class Person
        {
            public string Card;
            public TimerState Timer;
            public DateTime Heard;                                  // from a PC with that timer
            public readonly List<(string Id, string From, bool Nudge, DateTime At)> Gifts = new();
            public readonly Dictionary<string, DateTime> Gave = new();      // "to,nudge" and when
        }

        readonly string folder;
        readonly People people;
        readonly Dictionary<string, Person> all = new();

        public Rooms(string folder, People people) { this.folder = Path.Combine(folder, "people"); this.people = people; }

        string FileOf(string name) => Path.Combine(folder, name + ".room");

        Person Of(string name)
        {
            if (all.TryGetValue(name, out var p)) return p;
            p = new Person();
            if (File.Exists(FileOf(name)))
                foreach (string line in File.ReadAllLines(FileOf(name)))
                {
                    int eq = line.IndexOf('=');
                    if (eq < 1) continue;
                    var v = line[(eq + 1)..].Split(',');
                    if (line.StartsWith("card=")) p.Card = GoodCard(line[5..]);
                    else if (line.StartsWith("timer=")) p.Timer = TimerState.Read(line[6..]);
                    else if (line.StartsWith("gift=") && v.Length == 4 && Moment.Read(v[3], out var at)) p.Gifts.Add((v[0], v[1], v[2] == "1", at));
                    else if (line.StartsWith("gave=") && v.Length == 3 && Moment.Read(v[2], out var when)) p.Gave[v[0] + "," + v[1]] = when;
                }
            return all[name] = p;
        }

        void Save(string name, Person p)
        {
            var lines = new List<string>();
            if (p.Card != null) lines.Add("card=" + p.Card);
            if (p.Timer != null) lines.Add("timer=" + p.Timer);
            lines.AddRange(p.Gifts.Select(g => $"gift={g.Id},{g.From},{(g.Nudge ? 1 : 0)},{Moment.Write(g.At)}"));
            lines.AddRange(p.Gave.Select(g => $"gave={g.Key},{Moment.Write(g.Value)}"));
            Directory.CreateDirectory(folder);
            File.WriteAllLines(FileOf(name) + ".new", lines);
            File.Move(FileOf(name) + ".new", FileOf(name), true);
        }

        /// <returns>The card as it is kept, or null when it is none.</returns>
        static string GoodCard(string card)
        {
            var p = card.Split(',');
            if (card.Length > 800 || p.Length != 4 || !Records.Number(p[3], out long hat) || hat > Room.LastHat) return null;
            return Room.CardOf(Room.Clean(p[0], Room.LongestName), p[1] == "1", Room.Clean(p[2], 60), (int)hat);
        }

        static bool Busy(Person p, DateTime utc) => p.Timer is { Ended: false } t && utc - p.Heard < Gone && utc < t.Started.AddMinutes(t.Length == 0 ? FocusTimer.Longest : t.Length);

        static bool May(Person from, string to, bool nudge, DateTime utc) => !from.Gave.TryGetValue(to + "," + (nudge ? 1 : 0), out var last) || utc - last >= (nudge ? BetweenNudges : BetweenTreats) || last > utc;

        /// <summary>Takes a letter from one of somebody's PCs and writes the answer. Throws a FormatException when it makes no sense.</summary>
        public byte[] Answer(string name, byte[] letter, DateTime utc)
        {
            if (letter.Length > Room.LongestLetter) throw new FormatException("too long");
            var lines = Encoding.ASCII.GetString(letter).Split('\n');
            var first = lines[0].Split(' ');
            if (first.Length != 2 || first[0] != Room.Hello || !Records.Day(first[1], out var today) || today.Year < 2000 || today.Year > 9000) throw new FormatException("not a kitty");
            lock (all)
            {
                var me = Of(name);
                bool changed = false;
                foreach (string line in lines.Skip(1))
                {
                    int eq = line.IndexOf('=');
                    if (eq < 1) continue;
                    string value = line[(eq + 1)..];
                    switch (line[..eq])
                    {
                        case "card":
                            string card = GoodCard(value) ?? throw new FormatException("not a card");
                            if (card != me.Card) { me.Card = card; changed = true; }
                            break;
                        case "timer":
                            var timer = TimerState.Read(value) ?? throw new FormatException("not a timer");
                            // A clock that is far ahead must not keep somebody studying for ever.
                            if (timer.Started > utc.AddDays(1) || timer.Seen > utc.AddDays(1)) throw new FormatException("not now");
                            string before = me.Timer?.Text(false);
                            me.Timer = TimerState.Merge(me.Timer, timer);
                            if (me.Timer.Text(false) != before) changed = true;
                            if (!timer.Ended && timer.Id == me.Timer.Id) me.Heard = utc;
                            break;
                        case "got": if (me.Gifts.RemoveAll(g => g.Id == value) > 0) changed = true; break;
                        case "give":
                            var p = value.Split(',');
                            if (p.Length != 3 || p[0].Length > 20 || !p[0].All(char.IsAsciiLetterOrDigit) || p[2] is not ("0" or "1")) throw new FormatException("not a gift");
                            bool nudge = p[2] == "1";
                            if (p[1] == name || !people.Names.Contains(p[1]) || !May(me, p[1], nudge, utc)) break;
                            var to = Of(p[1]);
                            if (to.Card == null || to.Gifts.Count >= MostGifts || nudge && Busy(to, utc)) break;        // never wakes somebody who is studying
                            to.Gifts.Add((p[0], name, nudge, utc));
                            Save(p[1], to);
                            me.Gave[p[1] + "," + p[2]] = utc; changed = true;
                            break;
                    }
                }
                if (me.Gifts.RemoveAll(g => utc - g.At > (g.Nudge ? BetweenNudges : KeepTreat)) > 0) changed = true;
                if (changed) Save(name, me);

                var s = new StringBuilder(Room.Hello).Append("\nme=").Append(name).Append('\n');
                if (me.Timer != null) s.Append("timer=").Append(me.Timer).Append('\n');
                foreach (var g in me.Gifts) s.Append($"gift={g.Id},{g.From},{(g.Nudge ? 1 : 0)}\n");
                foreach (string n in people.Names.ToList())
                {
                    if (n == name) continue;
                    var p = Of(n);
                    if (p.Card == null) continue;                   // hasn't come in yet
                    var c = p.Card.Split(',');
                    bool busy = Busy(p, utc);
                    var (day, week) = people.StoreOf(n).Minutes(today);
                    s.Append("friend=").Append(new Friend
                    {
                        Login = n, Cat = Uri.UnescapeDataString(c[0]), Female = c[1] == "1", Look = Uri.UnescapeDataString(c[2]), Hat = int.Parse(c[3]), Studying = busy,
                        Started = busy ? p.Timer.Started : default, Length = busy ? p.Timer.Length : 0, Subject = busy ? p.Timer.Subject : "", Today = day, Week = week,
                        MayTreat = May(me, n, false, utc), MayNudge = !busy && May(me, n, true, utc),
                    }.Text()).Append('\n');
                }
                return Encoding.ASCII.GetBytes(s.ToString());
            }
        }
    }
}
