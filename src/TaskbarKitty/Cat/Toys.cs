using System;
using System.Collections.Generic;

namespace TaskbarKitty
{
    /// <summary>A ball of yarn, or a treat: falls, bounces, rolls to a stop, and is put away after a while.</summary>
    public sealed class Yarn
    {
        /// <summary>The middle of the ball, and the line it rests on.</summary>
        public double X, Y;
        /// <summary>Something to eat instead of something to bat.</summary>
        public readonly bool Food;
        /// <summary>How much of it is gone: at three there is nothing left.</summary>
        public int Bites;
        double vx, vy, age;

        public Yarn(double x, double y, double speed = 0, bool food = false) { X = x; Y = y; vx = speed; Food = food; }

        public bool Done { get { return age > (Food ? 90 : 25) || Bites >= 3; } }

        public void Bat(double x, double y) { vx = x; vy = y; }

        public void Update(double dt, IReadOnlyList<Ledge> ledges, double scale)
        {
            if (Bites == 0) age += dt;                  // nobody takes it away while she is eating
            double before = Y, minX = double.MaxValue, maxX = double.MinValue;
            foreach (var l in ledges) { minX = Math.Min(minX, l.Left); maxX = Math.Max(maxX, l.Right); }

            vy += 900 * scale * dt;
            X += vx * dt;
            Y += vy * dt;
            if (X < minX) { X = minX; vx = Math.Abs(vx); }
            if (X > maxX) { X = maxX; vx = -Math.Abs(vx); }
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
            vx -= vx * Math.Min(1, dt * 2);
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
