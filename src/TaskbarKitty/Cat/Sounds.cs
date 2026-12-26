using System;
using System.IO;

namespace TaskbarKitty
{
    /// <summary>Her voice, worked out rather than recorded, so there is no recording to license. Both are WAV files.</summary>
    public static class Sounds
    {
        const int Rate = 22050;

        /// <summary>A small "mee-ow": a gliding voice through a mouth that opens and closes.</summary>
        public static byte[] Meow()
        {
            const double length = .75;
            var s = new double[(int)(Rate * length)];
            double phase = 0;
            for (int i = 0; i < s.Length; i++)
            {
                double t = i / (double)s.Length;
                double pitch = Along(t, 520, 760, 700, 430) * (1 + .012 * Math.Sin(i * 2 * Math.PI * 6 / Rate));
                double f1 = Along(t, 420, 850, 950, 480), f2 = Along(t, 2500, 2000, 1500, 900);
                phase += pitch / Rate;
                double v = 0;
                for (int h = 1; h * pitch < Rate / 2 - 500; h++)
                {
                    double f = h * pitch;
                    v += Math.Sin(phase * h * 2 * Math.PI) / h * (Peak(f, f1, 220) + .7 * Peak(f, f2, 320) + .15 * Peak(f, 3600, 500) + .04);
                }
                s[i] = v * Math.Min(1, t * 9) * Math.Pow(Math.Min(1, (1 - t) * 2.2), 1.5);
            }
            return Wav(s, .35);
        }

        /// <summary>Three seconds of purring: soft low puffs, a breath in and a breath out.</summary>
        public static byte[] Purr()
        {
            var rng = new Random(4);
            var s = new double[Rate * 3];
            double low = 0, lower = 0;
            for (int i = 0; i < s.Length; i++)
            {
                double t = i / (double)Rate, breath = t % 1.5 / 1.5, puffs = breath < .5 ? 26 : 23;
                double puff = Math.Pow(.5 + .5 * Math.Sin(t * 2 * Math.PI * puffs), 3);
                low += (rng.NextDouble() * 2 - 1 - low) * .09;
                lower += (low - lower) * .09;
                double ends = Math.Min(1, Math.Min(t * 4, (3 - t) * 3));
                s[i] = (lower + .05 * Math.Sin(t * 2 * Math.PI * puffs * 4)) * puff * (.45 + .55 * Math.Abs(Math.Sin(breath * 2 * Math.PI))) * ends;
            }
            return Wav(s, .3);
        }

        static double Along(double t, params double[] v)
        {
            double at = t * (v.Length - 1);
            int i = Math.Min(v.Length - 2, (int)at);
            double u = at - i; u = u * u * (3 - 2 * u);
            return v[i] + (v[i + 1] - v[i]) * u;
        }

        static double Peak(double f, double at, double width) { double d = (f - at) / width; return 1 / (1 + d * d); }

        static byte[] Wav(double[] s, double loudest)
        {
            double top = 1e-9;
            foreach (double v in s) top = Math.Max(top, Math.Abs(v));
            var file = new MemoryStream();
            var w = new BinaryWriter(file);
            w.Write(0x46464952); w.Write(36 + s.Length * 2); w.Write(0x45564157);                   // RIFF, WAVE
            w.Write(0x20746D66); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(0x61746164); w.Write(s.Length * 2);                                             // data
            foreach (double v in s) w.Write((short)(v / top * loudest * short.MaxValue));
            return file.ToArray();
        }
    }
}
