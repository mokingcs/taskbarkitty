using System;
using System.IO;

namespace TaskbarKitty
{
    /// <summary>Her voice: recordings of real cats, listed in sounds/README.txt. Never quite the same twice. Both give a WAV file.</summary>
    public static class Sounds
    {
        const int Meows = 8;
        static int last = -1;

        /// <summary>One of her meows, a little higher or lower each time, and not the one she just said.</summary>
        public static byte[] Meow(Random rng)
        {
            int which = rng.Next(last < 0 ? Meows : Meows - 1);
            if (last >= 0 && which >= last) which++;
            last = which;
            return Wav(Faster(Read("meow" + (which + 1), out int rate), .96 + rng.NextDouble() * .1), rate);
        }

        /// <summary>Three seconds of purring, from anywhere in a longer stretch.</summary>
        public static byte[] Purr(Random rng)
        {
            var all = Read("purr", out int rate);
            var s = new short[rate * 3];
            int from = rng.Next(all.Length - s.Length);
            for (int i = 0; i < s.Length; i++)
                s[i] = (short)(all[from + i] * Math.Min(1, Math.Min(i / (rate * .2), (s.Length - 1 - i) / (rate * .6))));
            return Wav(s, rate);
        }

        static short[] Faster(short[] s, double speed)
        {
            var to = new short[(int)((s.Length - 1) / speed)];
            for (int i = 0; i < to.Length; i++)
            {
                double at = i * speed; int n = (int)at;
                to[i] = (short)(s[n] + (s[n + 1] - s[n]) * (at - n));
            }
            return to;
        }

        /// <summary>The samples of one of the recordings, which are all mono and 16 bits.</summary>
        /// <param name="rate">Samples a second.</param>
        internal static short[] Read(string name, out int rate)
        {
            using (var from = typeof(Sounds).Assembly.GetManifestResourceStream(name + ".wav"))
            using (var r = new BinaryReader(from))
            {
                r.BaseStream.Position = 24;
                rate = r.ReadInt32();
                r.BaseStream.Position = 12;
                while (true)
                {
                    int part = r.ReadInt32(), length = r.ReadInt32();
                    if (part != 0x61746164) { r.BaseStream.Position += length; continue; }          // until "data"
                    var s = new short[length / 2];
                    for (int i = 0; i < s.Length; i++) s[i] = r.ReadInt16();
                    return s;
                }
            }
        }

        internal static byte[] Wav(short[] s, int rate)
        {
            var file = new MemoryStream();
            var w = new BinaryWriter(file);
            w.Write(0x46464952); w.Write(36 + s.Length * 2); w.Write(0x45564157);                   // RIFF, WAVE
            w.Write(0x20746D66); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(0x61746164); w.Write(s.Length * 2);                                             // data
            foreach (short v in s) w.Write(v);
            return file.ToArray();
        }
    }
}
