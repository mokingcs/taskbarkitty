using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace TaskbarKitty
{
    /// <summary>Who may use the server. people.txt has a name and the hash of a key on each line; the keys themselves are kept nowhere.</summary>
    public sealed class People
    {
        readonly string folder, file;
        readonly Dictionary<string, Store> stores = new();

        public People(string folder)
        {
            this.folder = folder; file = Path.Combine(folder, "people.txt");
            Directory.CreateDirectory(folder);
        }

        public string Folder => folder;
        List<string[]> All() => File.Exists(file) ? File.ReadAllLines(file).Select(l => l.Split(' ')).Where(p => p.Length == 2).ToList() : new();
        void Save(List<string[]> all) { File.WriteAllLines(file + ".new", all.Select(p => p[0] + " " + p[1])); File.Move(file + ".new", file, true); }
        static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

        public IEnumerable<string> Names => All().Select(p => p[0]);
        public static bool GoodName(string name) => name.Length is > 0 and <= 30 && name.All(ch => ch is >= 'a' and <= 'z' or >= '0' and <= '9' or '-');

        /// <returns>A new key. The one this person had before stops working; what they have done stays.</returns>
        public string Add(string name)
        {
            string key = RandomNumberGenerator.GetHexString(40, true);
            Save(All().Where(p => p[0] != name).Append(new[] { name, Hash(key) }).ToList());
            return key;
        }

        /// <summary>The key stops working. The file with what they have done is left alone.</summary>
        public bool Remove(string name)
        {
            var all = All();
            if (all.RemoveAll(p => p[0] == name) == 0) return false;
            Save(all);
            return true;
        }

        /// <returns>Null when nobody has this key.</returns>
        public string NameOf(string key)
        {
            string hash = Hash(key);
            return All().FirstOrDefault(p => CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(p[1]), Encoding.ASCII.GetBytes(hash)))?[0];
        }

        /// <summary>Something that changes with the key, so that what an old link asked for ends with it.</summary>
        public string MarkOf(string name) => All().FirstOrDefault(p => p[0] == name)?[1][..16];

        public Store StoreOf(string name)
        {
            lock (stores) return stores.TryGetValue(name, out var store) ? store : stores[name] = new Store(Path.Combine(folder, "people", name + ".txt"));
        }
    }
}
