using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TaskbarKitty
{
    /// <summary>
    /// What everybody on this server sees of each other: a cat, whether it is studying, and for how long. Never what somebody wants to finish.
    /// Also passes on treats, nudges and finds, and one person's timer between their own PCs. Kept in a small file for each person.
    /// </summary>
    public sealed class Rooms
    {
        static readonly TimeSpan Gone = TimeSpan.FromMinutes(5), BetweenTreats = TimeSpan.FromMinutes(10), BetweenNudges = TimeSpan.FromHours(1), KeepTreat = TimeSpan.FromDays(7);
        const int MostGifts = 20, MostPhones = 5;

        sealed class Person
        {
            public string Card;
            public TimerState Timer;
            public Rounds Plan;
            /// <summary>The timer that was started on a phone, and the hours that clock is ahead there. No PC has to be on for it.</summary>
            public string Phone; public int Offset;
            public DateTime Heard;                                  // from a PC with that timer
            public readonly List<(string Id, string From, int What, DateTime At)> Gifts = new();
            /// <summary>Where to ring when the time is up, with the mark of the link that asked for it.</summary>
            public readonly List<(string Mark, string Address)> Phones = new();
            public string Rang;                                     // the last timer that was rung for
            // What: 0 for a treat, 1 for a nudge, and from 2 on for the finds.
            public readonly Dictionary<string, DateTime> Gave = new();      // "to,nudge" and when
        }

        readonly string folder;
        readonly People people;
        readonly Alerts alerts;
        readonly Dictionary<string, Person> all = new();

        public Rooms(string folder, People people, Alerts alerts = null) { this.folder = Path.Combine(folder, "people"); this.people = people; this.alerts = alerts; ReadGoal(); ReadParties(); }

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
                    else if (line.StartsWith("rounds=")) p.Plan = Rounds.Read(line[7..]);
                    else if (line.StartsWith("phone=") && v.Length == 2 && int.TryParse(v[1], out int offset)) { p.Phone = v[0]; p.Offset = offset; }
                    else if (line.StartsWith("alert=") && v.Length == 2) p.Phones.Add((v[0], Uri.UnescapeDataString(v[1])));
                    else if (line.StartsWith("rang=")) p.Rang = line[5..];
                    else if (line.StartsWith("gift=") && v.Length == 4 && int.TryParse(v[2], out int what) && Moment.Read(v[3], out var at)) p.Gifts.Add((v[0], v[1], what, at));
                    else if (line.StartsWith("gave=") && v.Length == 3 && Moment.Read(v[2], out var when)) p.Gave[v[0] + "," + v[1]] = when;
                }
            return all[name] = p;
        }

        void Save(string name, Person p)
        {
            var lines = new List<string>();
            if (p.Card != null) lines.Add("card=" + p.Card);
            if (p.Timer != null) lines.Add("timer=" + p.Timer);
            if (p.Plan != null) lines.Add("rounds=" + p.Plan);
            if (p.Phone != null) lines.Add($"phone={p.Phone},{p.Offset}");
            lines.AddRange(p.Phones.Select(a => $"alert={a.Mark},{Uri.EscapeDataString(a.Address)}"));
            if (p.Rang != null) lines.Add("rang=" + p.Rang);
            lines.AddRange(p.Gifts.Select(g => $"gift={g.Id},{g.From},{g.What},{Moment.Write(g.At)}"));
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

        /// <summary>With the timer running and a sign of life. A phone in a pocket gives none: the server looks after that one.</summary>
        static bool Busy(Person p, DateTime utc) => p.Timer is { Ended: false } t && (utc - p.Heard < Gone || p.Phone == t.Id) && utc < t.Started.AddMinutes(t.Length == 0 ? FocusTimer.Longest : t.Length);

        static bool GoodId(string id) => id.Length is >= 8 and <= 20 && id.All(char.IsAsciiLetterOrDigit);

        // ---- a goal for the week with everybody ----

        readonly List<Party> parties = new();
        int goal;                                                   // hours, or 0
        string reached = "";                                        // the Monday of the last week in which it was
        string PartiesFile => Path.Combine(folder, "parties");

        void SaveParties() { Directory.CreateDirectory(folder); File.WriteAllLines(PartiesFile + ".new", parties.Select(p => p.ToString())); File.Move(PartiesFile + ".new", PartiesFile, true); }
        void ReadParties() { if (File.Exists(PartiesFile)) parties.AddRange(File.ReadAllLines(PartiesFile).Select(Party.Read).Where(p => p != null)); }

        /// <returns>What others may know of it, or null when everybody in it would rather not be seen.</returns>
        Party Seen(Party x, DateTime utc)
        {
            bool Shows(string n) => people.Names.Contains(n) && !people.StoreOf(n).Hidden;
            var who = x.Who.Where(w => Shows(w) && (utc < x.Start || Busy(Of(w), utc))).ToList();
            string from = Shows(x.From) ? x.From : who.FirstOrDefault();
            return from == null ? null : new Party { Id = x.Id, From = from, Minutes = x.Minutes, Start = x.Start, Who = who };
        }

        string GoalFile => Path.Combine(folder, "goal");

        void SaveGoal() { Directory.CreateDirectory(folder); File.WriteAllText(GoalFile + ".new", goal + "," + reached); File.Move(GoalFile + ".new", GoalFile, true); }

        void ReadGoal()
        {
            if (!File.Exists(GoalFile)) return;
            var p = File.ReadAllText(GoalFile).Split(',');
            if (p.Length == 2 && int.TryParse(p[0], out int g) && g is >= 0 and <= 1000) { goal = g; reached = p[1]; }
        }

        /// <returns>The hours, the minutes of everybody together, and the week when it was reached.</returns>
        string GoalNow(DateTime today)
        {
            string monday = Records.Day(today.AddDays(-(((int)today.DayOfWeek + 6) % 7)));
            int sum = people.Names.ToList().Select(people.StoreOf).Where(s => !s.Hidden).Sum(s => s.Minutes(today).Week);
            if (sum >= goal * 60 && string.CompareOrdinal(monday, reached) > 0) { reached = monday; SaveGoal(); }
            return $"{goal},{sum},{(reached == monday ? monday : "")}";
        }

        // ---- a phone, which is not always there: the server looks after its timer ----

        /// <summary>For everybody, or friends would only hear of it once that phone is looked at again.</summary>
        void SettleAll(DateTime utc) { foreach (string n in people.Names.ToList()) { var p = Of(n); if (Settle(n, p, utc)) Save(n, p); } }

        /// <summary>Keeps a timer from a phone going, and writes down what it came to when it is over.</summary>
        /// <returns>True when something changed.</returns>
        bool Settle(string name, Person p, DateTime utc)
        {
            if (p.Phone == null) return false;
            if (p.Timer == null || p.Timer.Id != p.Phone || p.Timer.Ended) { p.Phone = null; return true; }
            var ends = p.Timer.Started.AddMinutes(p.Timer.Length == 0 ? FocusTimer.Longest : p.Timer.Length);
            if (utc < ends) { p.Timer.Seen = utc; p.Heard = utc; return false; }
            End(name, p, ends);
            return true;
        }

        void End(string name, Person p, DateTime at)
        {
            var t = p.Timer;
            int minutes = (int)Math.Clamp(Math.Floor((at - t.Started).TotalMinutes + 1e-6), 0, t.Length == 0 ? FocusTimer.Longest : t.Length);
            // Changed in one go: nobody else holds on to it.
            p.Timer = TimerState.Read(t.ToString()); p.Timer.Ended = true; p.Timer.Seen = t.Started.AddMinutes(minutes);
            if (p.Plan != null) p.Plan.Over = true;
            var store = people.StoreOf(name);
            // A PC that hears of the end leaves it to whoever ended it, so this has to be written down here.
            if (minutes >= Study.Shortest && store.Get("s/" + t.Id) == null)
            {
                var book = new Journal(null, "phone");              // the same words as on a PC
                var day = Study.DayOf(t.Started.AddMinutes(p.Offset));
                new Study(_ => "", (_, _) => { }, book).Log(minutes, t.Goal, t.Started, day, t.Subject, t.Id);
                if (Study.FishFor(minutes) > 0) new Collection(book, new Random()).Find(day, false, t.Id);
                store.Put(book.Kind("s").Concat(book.Kind("g")).ToList());
            }
            p.Phone = null;
        }

        /// <summary>Rings the phones of everybody whose countdown just came to its end, wherever it was started. Not for one that was stopped before.</summary>
        public void Ring(DateTime utc)
        {
            lock (all)
                foreach (string name in people.Names.ToList())
                {
                    var p = Of(name);
                    if (p.Phones.Count == 0 || p.Timer is not { Length: > 0 } t || p.Rang == t.Id) continue;
                    var ends = t.Started.AddMinutes(t.Length);
                    // After a while it is no news any more, such as when the server was off.
                    if (utc < ends || utc - ends > TimeSpan.FromMinutes(2)) continue;
                    if (t.Ended ? t.Seen < ends.AddSeconds(-5) : p.Phone != t.Id && ends - p.Heard > Gone) continue;
                    p.Rang = t.Id;
                    string mark = people.MarkOf(name);
                    p.Phones.RemoveAll(a => a.Mark != mark);
                    Save(name, p);
                    foreach (var phone in p.Phones.ToList()) _ = RingOne(name, phone);
                }
        }

        async Task RingOne(string name, (string Mark, string Address) phone)
        {
            if (await alerts.Ring(phone.Address)) return;
            lock (all) { var p = Of(name); if (p.Phones.Remove(phone)) Save(name, p); }
        }

        /// <summary>What the page on a phone shows. It is asked to do one thing at most.</summary>
        /// <param name="offset">Minutes that the clock is ahead there.</param>
        public object Phone(string name, string[] words, int offset, DateTime utc)
        {
            lock (all)
            {
                var me = Of(name);
                var store = people.StoreOf(name);
                bool changed = false;
                SettleAll(utc);
                me.Offset = offset;
                if (words[0] is "start" or "stop" && me.Timer is { Ended: false })
                {
                    // Without a sign of a PC for a while, it ended when they went to sleep.
                    End(name, me, me.Phone == null && utc - me.Timer.Seen > TimeSpan.FromMinutes(10) ? me.Timer.Seen : utc); changed = true;
                }
                if (words[0] == "start")
                {
                    if (words.Length != 3 || !Records.Number(words[1], out long length) || length > FocusTimer.Longest) throw new FormatException("not a start");
                    me.Timer = new TimerState { Turn = (me.Timer?.Turn ?? 0) + 1, Id = Journal.NewId(), Started = utc, Seen = utc, Length = (int)length, Subject = Study.Clip(words[2].Trim(), 30) };
                    me.Plan = null; me.Phone = me.Timer.Id; me.Heard = utc; changed = true;
                }
                if (words[0] is "alert" or "quiet")
                {
                    if (words.Length != 2 || alerts?.Good(words[1]) != true) throw new FormatException("not a phone");
                    me.Phones.RemoveAll(a => a.Address == words[1]);
                    if (words[0] == "alert") me.Phones.Add((people.MarkOf(name), words[1]));
                    if (me.Phones.Count > MostPhones) me.Phones.RemoveAt(0);
                    changed = true;
                }
                if (changed) Save(name, me);
                var today = Study.DayOf(utc.AddMinutes(offset));
                var (day, week) = store.Minutes(today);
                bool on = Busy(me, utc);
                var card = (me.Card ?? Room.CardOf("", false, "", 0)).Split(',');
                return new
                {
                    cat = Uri.UnescapeDataString(card[0]), look = Uri.UnescapeDataString(card[2]), hat = int.Parse(card[3], System.Globalization.CultureInfo.InvariantCulture),
                    name = new Friend { Login = name }.Name, now = Ms(utc), running = on, started = on ? Ms(me.Timer.Started) : 0, length = on ? me.Timer.Length : 0, subject = on ? me.Timer.Subject : "", longest = FocusTimer.Longest, alerts = alerts?.PublicKey,
                    today = day, week, subjects = store.Subjects(today).Select(x => new { name = x.Name, today = x.Day, place = x.Place }).ToList(),
                    friends = people.Names.ToList().Where(n => n != name && !people.StoreOf(n).Hidden && Of(n).Card != null && Busy(Of(n), utc)).Select(n => new { name = new Friend { Login = n }.Name, subject = Of(n).Timer.Subject, started = Ms(Of(n).Timer.Started) }).ToList(),
                };
            }
        }

        static long Ms(DateTime utc) => (long)(utc - DateTime.UnixEpoch).TotalMilliseconds;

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
                var gave = new List<string>();
                SettleAll(utc);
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
                        case "rounds":
                            var plan = Rounds.Read(value) ?? throw new FormatException("not rounds");
                            if (plan.Id != me.Timer?.Id) break;
                            if (me.Plan?.Id == plan.Id && (me.Plan.Over || !plan.Over)) break;
                            me.Plan = plan; changed = true;
                            break;
                        case "goal":
                            if (!Records.Number(value, out long hours) || hours > 1000) throw new FormatException("not a goal");
                            if (!people.StoreOf(name).Hidden) { goal = (int)hours; SaveGoal(); }
                            break;
                        case "together":
                            var t = value.Split(',');
                            if (t.Length != 2 || !GoodId(t[0]) || !Records.Number(t[1], out long minutes) || minutes < Party.Least || minutes > FocusTimer.Longest) throw new FormatException("not a session");
                            parties.RemoveAll(x => utc > x.End || x.From == name && x.Id != t[0]);          // one at a time for each person
                            if (parties.Any(x => x.Id == t[0]) || people.StoreOf(name).Hidden) break;
                            parties.Add(new Party { Id = t[0], From = name, Minutes = (int)minutes, Start = utc.AddMinutes(Party.Lobby), Who = { name } });
                            SaveParties();
                            break;
                        case "join":
                            var party = parties.FirstOrDefault(x => x.Id == value);
                            if (party != null && !party.Who.Contains(name) && !people.StoreOf(name).Hidden) { party.Who.Add(name); SaveParties(); }
                            break;
                        case "got": if (me.Gifts.RemoveAll(g => g.Id == value) > 0) changed = true; break;
                        case "give":
                            var p = value.Split(',');
                            if (p.Length != 3 || !GoodId(p[0]) || !Records.Number(p[2], out long what) || what >= 2 + Collection.Finds.Length) throw new FormatException("not a gift");
                            bool nudge = what == 1;
                            // The answer to an earlier letter got lost: it has been given already.
                            if (what > 1 && p[1] != name && people.Names.Contains(p[1]) && people.StoreOf(p[1]).Get("g/" + p[0]) != null) { gave.Add(p[0]); break; }
                            if (p[1] == name || !people.Names.Contains(p[1]) || !May(me, p[1], nudge, utc)) break;
                            var to = Of(p[1]);
                            if (to.Card == null || to.Gifts.Count >= MostGifts || nudge && Busy(to, utc))        // never wakes somebody who is studying
                            {
                                // Not a word about why, when they would rather not be seen.
                                if (to.Card != null && people.StoreOf(p[1]).Hidden) { me.Gave[p[1] + "," + (nudge ? 1 : 0)] = utc; changed = true; }
                                break;
                            }
                            if (what > 1)
                            {
                                // Written down for both, so that it is with the one or with the other whatever becomes of their letters.
                                people.StoreOf(p[1]).Put(new[] { KeyValuePair.Create("g/" + p[0], Records.Day(today) + "," + (what - 2)) });
                                people.StoreOf(name).Put(new[] { KeyValuePair.Create("c/" + p[0] + "/swap" + (what - 2), "1") });
                                gave.Add(p[0]);
                            }
                            to.Gifts.Add((p[0], name, (int)what, utc));
                            Save(p[1], to);
                            me.Gave[p[1] + "," + (nudge ? 1 : 0)] = utc; changed = true;
                            break;
                    }
                }
                if (me.Gifts.RemoveAll(g => utc - g.At > (g.What == 1 ? BetweenNudges : KeepTreat)) > 0) changed = true;
                if (changed) Save(name, me);

                var s = new StringBuilder(Room.Hello).Append("\nme=").Append(name).Append('\n');
                if (me.Timer != null) s.Append("timer=").Append(me.Timer).Append('\n');
                if (me.Plan != null && me.Plan.Id == me.Timer?.Id) s.Append("rounds=").Append(me.Plan).Append('\n');
                s.Append("level=").Append(Records.Level).Append("\nhats=").Append(Room.LastHat).Append("\nfinds=").Append(Collection.Finds.Length).Append('\n');
                foreach (string id in gave) s.Append("gave=").Append(id).Append('\n');
                parties.RemoveAll(x => utc > x.End);
                foreach (var x in parties.Select(x => Seen(x, utc)).Where(x => x != null)) s.Append("together=").Append(x).Append('\n');
                if (goal > 0) s.Append("goal=").Append(GoalNow(today)).Append('\n');
                foreach (var g in me.Gifts) s.Append($"gift={g.Id},{g.From},{g.What}\n");
                foreach (string n in people.Names.ToList())
                {
                    if (n == name) continue;
                    var p = Of(n);
                    if (p.Card == null) continue;                   // hasn't come in yet
                    var c = p.Card.Split(',');
                    var kept = people.StoreOf(n);
                    bool busy = Busy(p, utc) && !kept.Hidden;
                    var (day, week) = kept.Hidden ? (0, 0) : kept.Minutes(today);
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
