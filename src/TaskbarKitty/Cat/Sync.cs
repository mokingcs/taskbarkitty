using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace TaskbarKitty
{
    /// <summary>What she and her server say to each other: a first line, then a record on each line.</summary>
    public static class Letter
    {
        public const string Hello = "kitty1";

        public static byte[] Write(string store, long revision, IEnumerable<KeyValuePair<string, string>> records)
        {
            var s = new StringBuilder(Hello).Append(' ').Append(store == "" ? "-" : store).Append(' ').Append(revision.ToString(CultureInfo.InvariantCulture)).Append('\n');
            foreach (var r in records) s.Append(r.Key).Append('=').Append(r.Value).Append('\n');
            return Encoding.ASCII.GetBytes(s.ToString());
        }

        /// <summary>Throws a FormatException when it is something else, such as the login page of a hotel.</summary>
        public static List<KeyValuePair<string, string>> Read(byte[] letter, out string store, out long revision)
        {
            var lines = Encoding.ASCII.GetString(letter).Split('\n');
            var first = lines[0].Split(' ');
            if (first.Length != 3 || first[0] != Hello || !Records.Number(first[2], out revision)) throw new FormatException("not a kitty server");
            store = first[1] == "-" ? "" : first[1];
            var records = new List<KeyValuePair<string, string>>();
            foreach (string line in lines.Skip(1))
            {
                int eq = line.IndexOf('=');
                if (eq > 0) records.Add(new KeyValuePair<string, string>(line.Substring(0, eq), line.Substring(eq + 1)));
            }
            return records;
        }
    }

    /// <summary>Keeps the journal the same on all your PCs, through a server of your own. Asks nothing at all until she has its link.</summary>
    public sealed class Sync
    {
        const double Every = 5 * 60, Soon = 10;
        const int Most = 2000;

        readonly Action<string, string> set;
        readonly Journal journal;
        readonly Func<string, string, byte[], byte[]> post;
        string address, token;
        double next = 5;
        int seen;
        bool greet;
        Task<Answer> asking;
        internal Task Asking { get { return asking; } }         // for the tests
        Dictionary<string, string> sent;

        sealed class Answer { public string Store, Problem; public long Revision; public List<KeyValuePair<string, string>> News; }

        /// <summary>Where the server is, or empty when there is none.</summary>
        public string Address { get { return address; } }
        internal string Key { get { return token; } }
        internal string Link { get { return address == "" ? "" : address + "#" + token; } }
        /// <summary>The server knows everything this version of her does. False until it has said so.</summary>
        public bool Newer { get; private set; }
        /// <summary>How often it worked.</summary>
        public int Times { get; private set; }
        /// <summary>Another PC has something new.</summary>
        public void Hurry(double seconds) { next = Math.Min(next, seconds); }
        /// <summary>How it is going, for in a menu.</summary>
        public string Status { get; private set; } = "Not synced yet";

        /// <param name="post">Sends bytes to an address with a token, and gives the answer or throws an IOException.</param>
        public Sync(Func<string, string> get, Action<string, string> set, Journal journal, Func<string, string, byte[], byte[]> post)
        {
            this.set = set; this.journal = journal; this.post = post;
            Take(get("Server"));
        }

        bool Take(string link)
        {
            address = token = "";
            int hash = link.IndexOf('#');
            if (hash < 0 || !Uri.TryCreate(link.Substring(0, hash), UriKind.Absolute, out var at) || at.UserInfo != "" || at.Query != "") return false;
            string key = link.Substring(hash + 1);
            if (key.Length < 20 || key.Length > 100 || !key.All(ch => ch < 128 && char.IsLetterOrDigit(ch))) return false;
            if (at.Scheme != "https" && !(at.Scheme == "http" && AtHome(at))) return false;
            address = at.AbsoluteUri.TrimEnd('/'); token = key;
            return true;
        }

        /// <summary>Without https the key can be read along the way, so that is only for a server in the same house or on Tailscale.</summary>
        static bool AtHome(Uri at)
        {
            string host = at.DnsSafeHost;
            if (at.IsLoopback || host.IndexOf('.') < 0 && host.IndexOf(':') < 0) return true;
            if (host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".lan", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".home.arpa", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".ts.net", StringComparison.OrdinalIgnoreCase)) return true;
            if (!IPAddress.TryParse(host, out var ip)) return false;
            var b = ip.GetAddressBytes();
            if (b.Length == 16) return (b[0] & 0xFE) == 0xFC || b[0] == 0xFE && (b[1] & 0xC0) == 0x80;
            return b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] >= 16 && b[1] < 32 || b[0] == 100 && b[1] >= 64 && b[1] < 128;
        }

        /// <param name="link">The server's address, a #, and your key. Empty stops it; what is here stays here.</param>
        /// <returns>What was wrong with it, or null.</returns>
        public string Use(string link)
        {
            link = link.Trim();
            string before = address == "" ? "" : address + "#" + token;
            if (link != "" && !Take(link))
            {
                Take(before);
                return "That is not a link I can use. It looks like https://your-server/#key. With http:// it only works for a server at home.";
            }
            if (link == "") address = token = "";
            asking = null; Newer = false;           // whatever was on its way came from another server
            greet = address != ""; next = 0; Status = "Not synced yet";
            set("Server", address == "" ? "" : address + "#" + token);
            return null;
        }

        /// <returns>Something to say, or null.</returns>
        public string Tick(double dt, DateTime now)
        {
            if (address == "") return null;
            next -= dt;
            if (asking != null)
            {
                if (!asking.IsCompleted) return null;
                var a = asking.Status == TaskStatus.RanToCompletion ? asking.Result : new Answer { Problem = "something went wrong" };
                asking = null;
                bool first = greet; greet = false;
                if (a.Problem != null)
                {
                    next = Every;
                    Status = "Not synced: " + a.Problem;
                    return first ? "I couldn't reach your server: " + a.Problem + ". I'll keep trying." : null;
                }
                Newer = a.News.Any(p => p.Key == "level" && p.Value == Records.Level);
                journal.Receive(a.Store, a.Revision, sent, a.News);
                seen = journal.Version; Times++;
                Status = "Synced at " + now.ToString("HH:mm", CultureInfo.InvariantCulture);
                next = journal.UnsentTo(Newer) ? 0 : Every;
                return first ? "Found your server! I'll remember everything on all your PCs now." : null;
            }
            if (seen != journal.Version) { seen = journal.Version; next = Math.Min(next, Soon); }       // tell it soon, though not for every pet
            if (next > 0) return null;
            next = Every;
            sent = journal.ToSend(Most, Newer);
            var letter = Letter.Write(journal.Store, journal.Revision, sent);
            string to = address + "/v1/sync", key = token;
            asking = Task.Run(() =>
            {
                try
                {
                    var news = Letter.Read(post(to, key, letter), out string store, out long revision);
                    return new Answer { Store = store, Revision = revision, News = news };
                }
                catch (IOException e) { return new Answer { Problem = e.Message }; }
                catch (FormatException) { return new Answer { Problem = "there is something else at that address" }; }
            });
            return null;
        }
    }
}
