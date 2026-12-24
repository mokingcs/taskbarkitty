using System;

namespace TaskbarKitty
{
    /// <summary>Decides what the cat does and where she is, in screen pixels. No Windows code here.</summary>
    public sealed class CatBrain
    {
        readonly Random rng;
        double vx, vy, targetX, stateLength = 4;

        public Pose Pose { get; private set; }
        public double Time { get; private set; }
        public bool FaceLeft { get; private set; }
        /// <summary>Left edge of the cat, and the line her paws are on.</summary>
        public double X, Feet;

        public CatBrain(Random rng) { this.rng = rng; }

        /// <param name="floor">Top edge of the taskbar.</param>
        /// <param name="scale">Screen pixels per cat pixel.</param>
        public void Update(double dt, double floor, double minX, double maxX, double scale)
        {
            Time += dt;
            if (Pose == Pose.Held) return;

            if (Pose == Pose.Fall)
            {
                vy += 900 * scale * dt;
                Feet += vy * dt;
                X += vx * dt;
                if (Feet >= floor) { Feet = floor; Enter(Pose.Sit, 2 + rng.NextDouble() * 3); }
                else if (vy > 0 && Time > 0.25 && floor - Feet > 60 * scale) Enter(Pose.Parachute, 0);
                X = Clamp(X, minX, maxX);
                return;
            }

            if (Pose == Pose.Parachute)
            {
                vy += (70 * scale - vy) * Math.Min(1, dt * 5);      // brakes to a gentle float
                vx -= vx * Math.Min(1, dt * 1.5);
                Feet += vy * dt;
                X = Clamp(X + (vx + Math.Sin(Time * 2) * 14 * scale) * dt, minX, maxX);
                if (Feet >= floor) { Feet = floor; Enter(Pose.Sit, 2 + rng.NextDouble() * 3); }
                return;
            }

            Feet = floor;                       // stay glued on, also when the taskbar slides away
            X = Clamp(X, minX, maxX);

            if (Pose == Pose.Walk)
            {
                targetX = Clamp(targetX, minX, maxX);
                double step = 22 * scale * dt;
                if (Math.Abs(targetX - X) <= step) { X = targetX; Enter(Pose.Sit, 3 + rng.NextDouble() * 6); }
                else X += targetX > X ? step : -step;
                return;
            }

            if (Time >= stateLength) ChooseNext(minX, maxX, scale);
        }

        void ChooseNext(double minX, double maxX, double scale)
        {
            if (Pose != Pose.Sit) { Enter(Pose.Sit, 3 + rng.NextDouble() * 6); return; }
            double r = rng.NextDouble();
            if (r < 0.40)
            {
                double d = (40 + rng.NextDouble() * 200) * scale;
                bool left = rng.Next(2) == 0;
                if (left && X - d < minX) left = false;
                else if (!left && X + d > maxX) left = true;
                WalkTo(X + (left ? -d : d));
            }
            else if (r < 0.65) Enter(Pose.Groom, 3 + rng.NextDouble() * 3);
            else if (r < 0.85) Enter(Pose.Sleep, 25 + rng.NextDouble() * 60);
            else Enter(Pose.Sit, 4 + rng.NextDouble() * 6);
        }

        bool InAir { get { return Pose == Pose.Held || Pose == Pose.Fall || Pose == Pose.Parachute; } }

        public void WalkTo(double x)
        {
            if (InAir) return;
            targetX = x;
            FaceLeft = x < X;
            Enter(Pose.Walk, 0);
        }

        public void Pet() { if (!InAir) Enter(Pose.Happy, 3); }
        public void Nap() { if (!InAir) Enter(Pose.Sleep, 120); }
        public void PickUp() { Enter(Pose.Held, 0); }

        public void Drop(double throwX, double throwY, double scale)
        {
            double max = 500 * scale;
            vx = Clamp(throwX, -max, max);
            vy = Clamp(throwY, -max, max);
            Enter(Pose.Fall, 0);
        }

        void Enter(Pose pose, double length) { Pose = pose; Time = 0; stateLength = length; }

        static double Clamp(double v, double lo, double hi) { return Math.Max(lo, Math.Min(Math.Max(lo, hi), v)); }
    }
}
