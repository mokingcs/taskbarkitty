using System;

namespace TaskbarKitty
{
    /// <summary>
    /// Something soft to hear while you study. Rain and fire are made here out of noise, so there is nothing to download and nobody to ask;
    /// the purring is her own. Each is a stretch that ends where it begins, so it can go round and round.
    /// </summary>
    public static class Ambience
    {
        public static readonly string[] Kinds = { "Off", "Rain", "Fireplace", "Purring" };
        const int Rate = 22050, Seconds = 14;

        /// <param name="loudness">From 0 to 100.</param>
        /// <returns>One round of it: a single channel of 16 bits.</returns>
        public static short[] Round(int kind, int loudness, out int rate)
        {
            double[] s;
            rate = Rate;
            if (kind == 3)
            {
                var purr = Sounds.Read("purr", out rate);
                s = new double[purr.Length];
                for (int i = 0; i < s.Length; i++) s[i] = purr[i] / 32768.0;
            }
            else s = kind == 2 ? Fire(new Random(4)) : Rain(new Random(9));
            s = Circle(s, rate / 2);
            double sum = 0, top = 0;
            foreach (double v in s) { sum += v * v; top = Math.Max(top, Math.Abs(v)); }
            // As loud as each other, and never so loud that it cracks. An ear hears steps in loudness, not in size.
            double soft = Math.Min(.16 / Math.Sqrt(sum / s.Length + 1e-12), .95 / Math.Max(top, 1e-6)) * Math.Pow(Math.Max(0, Math.Min(100, loudness)) / 100.0, 1.6);
            var made = new short[s.Length];
            for (int i = 0; i < made.Length; i++) made[i] = (short)(s[i] * soft * 32767);
            return made;
        }

        public static byte[] Wav(int kind, int loudness) { var s = Round(kind, loudness, out int rate); return Sounds.Wav(s, rate); }

        /// <summary>Lets the end run over into the beginning, without a click or a dip.</summary>
        static double[] Circle(double[] s, int over)
        {
            var to = new double[s.Length - over];
            Array.Copy(s, to, to.Length);
            for (int i = 0; i < over; i++)
            {
                double at = (i + .5) / over * Math.PI / 2;
                to[i] = s[i] * Math.Sin(at) + s[to.Length + i] * Math.Cos(at);
            }
            return to;
        }

        static double[] Rain(Random rng)
        {
            var s = new double[Rate * Seconds];
            double low = 0, lower = 0;
            for (int i = 0; i < s.Length; i++)
            {
                double white = rng.NextDouble() * 2 - 1;
                low += (white - low) * .35; lower += (white - lower) * .03;
                s[i] = (low - lower) * .5 + lower * .8;
            }
            // Drops on the window sill, each a short high plop.
            for (int n = 0; n < Seconds * 38; n++)
            {
                int at = rng.Next(s.Length); double pitch = 900 + rng.NextDouble() * 2600, loud = .04 + Math.Pow(rng.NextDouble(), 4) * .3;
                for (int i = 0; i < Rate / 40 && at + i < s.Length; i++) s[at + i] += Math.Sin(i * pitch * 2 * Math.PI / Rate) * Math.Exp(-i / (Rate * .005)) * loud;
            }
            return s;
        }

        static double[] Fire(Random rng)
        {
            var s = new double[Rate * Seconds];
            double low = 0, lower = 0, breath = 0, aim = 0;
            for (int i = 0; i < s.Length; i++)
            {
                double white = rng.NextDouble() * 2 - 1;
                if (i % (Rate / 3) == 0) aim = rng.NextDouble();
                breath += (aim - breath) * .0002;                   // it flares up and settles down
                low += (white - low) * .06; lower += (low - lower) * .05;
                s[i] = (lower * 2.2 + low * .35) * (.7 + breath * .6);
            }
            // Wood that crackles: a few single ones, and now and then some together.
            for (int n = 0; n < Seconds * 5; n++)
            {
                int at = rng.Next(s.Length), many = rng.Next(6) == 0 ? 6 : 1;
                for (int k = 0; k < many; k++, at += rng.Next(Rate / 60, Rate / 12))
                {
                    double loud = .05 + Math.Pow(rng.NextDouble(), 3) * .3, dull = 0, by = .25 + rng.NextDouble() * .5;
                    for (int i = 0; i < Rate / 50 && at + i < s.Length; i++) { dull += (rng.NextDouble() * 2 - 1 - dull) * by; s[at + i] += dull * Math.Exp(-i / (Rate * .003)) * loud; }
                }
            }
            return s;
        }
    }
}
