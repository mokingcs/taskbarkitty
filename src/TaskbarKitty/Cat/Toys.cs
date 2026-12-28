using System;
using System.Collections.Generic;

namespace TaskbarKitty
{
    /// <summary>What was thrown for her.</summary>
    public enum Toss { Yarn, Treat, Mouse, Fish, Gift }

    /// <summary>A ball of yarn, a treat or a wind-up mouse: falls, bounces, rolls to a stop, and is put away after a while.</summary>
    public sealed class Yarn
    {
        /// <summary>The middle of the ball, and the line it rests on.</summary>
        public double X, Y;
        /// <summary>Something to eat instead of something to bat.</summary>
        public readonly bool Food;
        /// <summary>A wind-up mouse, which runs from her.</summary>
        public readonly bool Runs;
        /// <summary>A golden fish, earned by studying.</summary>
        public readonly bool Golden;
        /// <summary>Something she found for you, which she leaves alone: its number in the <see cref="Collection"/>, else -1.</summary>
        public readonly int Find;
        /// <summary>It is heading left.</summary>
        public bool FaceLeft { get; private set; }
        /// <summary>How much of it is gone: at three there is nothing left.</summary>
        public int Bites;
        double vx, vy, age, dash, rest, minX = double.MinValue, maxX = double.MaxValue;
        int slips;
        bool caught;
        static readonly Random rng = new Random();

        public Yarn(double x, double y, double speed = 0, Toss what = Toss.Yarn, int find = 0) { X = x; Y = y; vx = speed; Golden = what == Toss.Fish; Food = what == Toss.Treat || Golden; Find = what == Toss.Gift ? find : -1; Runs = what == Toss.Mouse; FaceLeft = speed < 0; }

        public bool Done { get { return caught || age > (Food ? 90 : Runs || Find >= 0 ? 60 : 25) || Bites >= 3; } }

        public void Bat(double x, double y) { vx = x; vy = y; }

        /// <summary>Darts off when she comes near, until its spring needs a rest.</summary>
        public void Flee(double from, double scale)
        {
            if (dash > 0 || rest > 0 || Math.Abs(X - from) > 170 * scale) return;
            double way = X < from ? -1 : 1;
            if (way < 0 ? X - minX < 60 * scale : maxX - X < 60 * scale) way = -way;        // cornered: straight past her
            Dash(way, scale);
        }

        void Dash(double way, double scale) { dash = .6 + rng.NextDouble() * .6; rest = .9 + rng.NextDouble() * .7; vx = way * 75 * scale; FaceLeft = way < 0; }

        /// <summary>She has her paws on it. It gets away twice.</summary>
        /// <returns>True when this time it doesn't.</returns>
        public bool Catch(double way, double scale)
        {
            if (++slips >= 3) return caught = true;
            if (way < 0 ? X - minX < 60 * scale : maxX - X < 60 * scale) way = -way;
            Dash(way, scale);
            vy = -110 * scale;
            return false;
        }

        public void Update(double dt, IReadOnlyList<Ledge> ledges, double scale)
        {
            if (Bites == 0) age += dt;                  // nobody takes it away while she is eating
            double before = Y;
            minX = double.MaxValue; maxX = double.MinValue;
            foreach (var l in ledges) { minX = Math.Min(minX, l.Left); maxX = Math.Max(maxX, l.Right); }

            bool running = dash > 0;
            if (running) dash -= dt; else if (rest > 0) rest -= dt;
            vy += 900 * scale * dt;
            X += vx * dt;
            Y += vy * dt;
            if (X < minX) { X = minX; vx = Math.Abs(vx); FaceLeft = false; }
            if (X > maxX) { X = maxX; vx = -Math.Abs(vx); FaceLeft = true; }
            if (vy <= 0) return;

            double floor = double.MaxValue, lowest = double.MinValue;
            foreach (var l in ledges)
            {
                if (X < l.Left || X > l.Right) continue;
                lowest = Math.Max(lowest, l.Y);
                if (l.Y >= before - 0.5) floor = Math.Min(floor, l.Y);
            }
            if (floor == double.MaxValue) floor = lowest;           // under everything: come back up
            if (lowest == double.MinValue || Y < floor) return;

            Y = floor;
            vy = vy > 60 * scale ? -vy * 0.5 : 0;
            if (!running) vx -= vx * Math.Min(1, dt * (Runs ? 8 : 2));
        }
    }

    /// <summary>Notices when the processor has been busy for a while, not just for a moment.</summary>
    public sealed class Workload
    {
        double busy, idle, total;

        /// <param name="idleTicks">Idle time so far, in any unit.</param>
        /// <param name="allTicks">All time so far, in the same unit.</param>
        /// <returns>True while it is hot.</returns>
        public bool Measure(double idleTicks, double allTicks, double dt)
        {
            double spent = allTicks - total, free = idleTicks - idle;
            bool first = total == 0;
            total = allTicks; idle = idleTicks;
            if (first || spent <= 0) return Hot;
            busy = 1 - free / spent > .8 ? Math.Min(40, busy + dt) : Math.Max(0, busy - dt * 2);
            if (busy >= 20) Hot = true; else if (busy == 0) Hot = false;
            return Hot;
        }

        public bool Hot { get; private set; }
    }

    /// <summary>Notices a long stretch at the PC without a pause.</summary>
    public sealed class BreakClock
    {
        public const double Every = 50 * 60, Pause = 5 * 60;
        double busy;

        public void Reset() { busy = 0; }

        /// <param name="idle">Seconds since the last key or mouse movement.</param>
        /// <returns>True once each time a break is due.</returns>
        public bool Tick(double dt, double idle)
        {
            if (idle >= Pause) { busy = 0; return false; }
            busy += dt;
            if (busy < Every) return false;
            busy = 0;
            return true;
        }
    }
}
