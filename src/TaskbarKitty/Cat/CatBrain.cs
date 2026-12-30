using System;
using System.Collections.Generic;
using System.Linq;

namespace TaskbarKitty
{
    /// <summary>Decides what the cat does and where she is, in screen pixels. No Windows code here.</summary>
    public sealed class CatBrain
    {
        /// <summary>From the middle of a climbing cat to the wall her paws are on, in cat units.</summary>
        const double ClimbReach = 13;

        readonly Random rng;
        double vx, vy, targetX, stateLength = 10, lastScale = 1;
        Ledge ground;               // what she stands on, as last seen
        bool hopping, launch, awayNap;
        long wall;                  // the window she is heading up, 0 when none
        int wallSide;               // 1 when the wall is on her right, -1 on her left
        double stillFor, lastMouseX, lastMouseY, pounceRest = 10, coveredFor, lastLaserX, laserStill;
        enum Plan { None, Groom, Nap, Chase, Come, Greet, Celebrate }
        Plan plan;                  // what she is on her way to the other cat, or to you, for
        bool running;
        int laps;                   // how often she still runs to and fro
        double home;                // around where
        double toBed;               // how long she will stay in the bed she is walking to, 0 when she isn't
        bool peek;                  // she only wants to sit in it
        bool outing;                // you sent her on this walk
        bool focusNap, meowNext;    // asleep because you are working; and what she does after stretching

        public Pose Pose { get; private set; }
        public double Time { get; private set; }
        int fast = 1;               // how many times her walking speed she goes
        /// <summary>What she looks like: a walk in a hurry is a run.</summary>
        public Pose Look { get { return Pose == Pose.Walk && fast > 1 ? Pose.Run : Pose; } }
        public bool FaceLeft { get; private set; }
        /// <summary>Left edge of the cat, and the line her paws are on.</summary>
        public double X, Feet;

        /// <summary>Where the mouse is. Left as NaN, she takes no interest in it.</summary>
        public double MouseX = double.NaN, MouseY;
        /// <summary>Where the laser dot is on the ground, or NaN when it is off.</summary>
        public double LaserX = double.NaN;
        /// <summary>The other cat, or null.</summary>
        public CatBrain Friend;
        /// <summary>The middle of her bed and the line it stands on, or NaN when she has none.</summary>
        public double BedX = double.NaN, BedY;
        /// <summary>The other cat is in it.</summary>
        public bool BedTaken;
        /// <summary>It is a cardboard box, which is for sitting in too.</summary>
        public bool BedIsBox;
        /// <summary>You are working against the clock, so she sleeps, except when you play with her.</summary>
        public bool Focus;
        /// <summary>She sits, lies and sleeps, and only walks to her bed or to something to eat.</summary>
        public bool Calm;
        /// <summary>Somebody is typing fast.</summary>
        public bool Typing;
        /// <summary>How well she knows you, 0 to 4. A friend comes over to you more often.</summary>
        public int Fondness;
        /// <summary>Told when she is petted or has eaten.</summary>
        public Action<Deed> Did;
        /// <summary>Something makes her sleepy: a low battery, or the middle of the night.</summary>
        public bool Sleepy;
        /// <summary>The PC has been working hard.</summary>
        public bool Hot;
        /// <summary>Nobody has touched the PC for a while.</summary>
        public bool Away;
        /// <summary>Every window's whole top, also where another window is in front of it. May be null.</summary>
        public IReadOnlyList<Ledge> Covered;
        /// <summary>A ball of yarn to chase or a treat to eat, or null.</summary>
        public Yarn Toy { get { return toy; } set { toy = value != null && value.Find >= 0 ? null : value; } }       // her finds are for you
        Yarn toy;

        public CatBrain(Random rng) { this.rng = rng; }

        /// <param name="ledges">Everything she can stand on. Never empty.</param>
        /// <param name="scale">Screen pixels per cat pixel.</param>
        public void Update(double dt, IReadOnlyList<Ledge> ledges, double scale)
        {
            Time += dt;
            fast = 1;
            pounceRest -= dt;
            lastScale = scale;
            if (Pose == Pose.Held) return;

            double half = CatArt.W * scale / 2;
            double minX = ledges.Min(l => l.Left), maxX = ledges.Max(l => l.Right) - 2 * half;

            if (Pose == Pose.Fall || Pose == Pose.Parachute || Pose == Pose.Leap || Pose == Pose.Dive)
            {
                Fly(dt, ledges, half, minX, maxX, scale);
                return;
            }
            if (Pose == Pose.Climb) { Climb(dt, ledges, half, scale); return; }

            X = Clamp(X, minX, maxX);
            bool standing = Stand(ledges, half, scale);
            if (standing) coveredFor = 0;
            else if (Cling(half))                   // another window came in front: it may be gone again in a moment
            {
                coveredFor += dt;
                standing = coveredFor < 2 || Pose == Pose.Crouch;
                if (!standing) { Forget(); if (TryHop(ledges, scale, true)) return; }
            }
            if (!standing)                          // the window closed, or she walked off the end
            {
                coveredFor = 0;
                // The next screen's taskbar is higher than this one: jump up to it.
                var floors = ledges.Where(l => Over(l, X + half)).ToList();
                var step = floors.FirstOrDefault(l => l.Id < 0 && l.Y < Feet);
                if (step != null && !floors.Any(l => l.Y >= Feet - scale))
                {
                    Jump(step, X + half, X + half + (FaceLeft ? -half : half), scale);
                    Launch();                       // no time to crouch with nothing underfoot
                    return;
                }
                vx = Pose == Pose.Walk ? (FaceLeft ? -1 : 1) * CatArt.WalkSpeed * scale : 0;
                vy = 0; ground = null; hopping = false; Forget();
                Enter(Pose.Fall, 0);
                return;
            }

            if (Pose == Pose.Crouch)
            {
                if (Time < stateLength) return;
                if (launch) Launch(); else Enter(Pose.Sit, 2 + rng.NextDouble() * 3);
                return;
            }

            // it was pulled out from under her, or swapped for the other kind
            if (InBed && (!(Math.Abs(BedX - (X + half)) < 4 * scale) || BedIsBox != (Pose != Pose.Nest))) { Enter(Pose.Stretch, 2.5); return; }

            // a message she has to give comes first
            if (Away && !Asleep && Pose != Pose.Meow && !meowNext) { awayNap = true; Forget(); Enter(Pose == Pose.Boxed ? Pose.BoxNap : Pose.Sleep, double.MaxValue); return; }
            if (!Away && awayNap) { awayNap = false; if (Asleep) Enter(Pose.Stretch, 2.5); }

            if (Toy != null && (Toy.Food ? Dine(ledges, half, minX, maxX, scale) : !Calm && Play(half, scale))) return;

            if (!Calm && !double.IsNaN(LaserX) && Chase(dt, half, scale)) return;

            if (Focus)
            {
                bool free = Pose == Pose.Sit || Pose == Pose.Groom || Pose == Pose.Boxed || Pose == Pose.Type || Pose == Pose.Walk && toBed == 0 && !outing;
                if (free && Toy == null && double.IsNaN(LaserX)) { Forget(); focusNap = true; LongNap(double.MaxValue, scale); return; }
            }
            else if (focusNap)
            {
                focusNap = false;
                if (Asleep) { Enter(Pose.Stretch, 2.5); return; }
            }

            if (Pose == Pose.Stalk)
            {
                if (Time >= stateLength)
                {
                    double at = double.IsNaN(MouseX) ? X + half : MouseX;
                    Jump(ground, X + half, Clamp(at, ground.Left, ground.Right), scale);
                }
                return;
            }

            if (Pose == Pose.Walk)
            {
                targetX = Clamp(targetX, minX, maxX);
                fast = !Calm && (running || Toy != null || !double.IsNaN(LaserX)) ? plan == Plan.Celebrate ? 3 : 2 : 1;
                double step = fast * CatArt.WalkSpeed * scale * dt;
                Time += (fast - 1) * dt;            // her legs keep up when she runs
                if (Math.Abs(targetX - X) > step) X += targetX > X ? step : -step;
                else
                {
                    X = targetX;
                    if (plan != Plan.None) Meet(minX, maxX, scale);
                    else if (toBed > 0)
                    {
                        bool there = !BedTaken && Math.Abs(BedX - (X + half)) < 4 * scale;
                        double stay = toBed; bool sitting = peek;
                        Forget();
                        Enter(!there ? (sitting ? Pose.Sit : Pose.Sleep) : !BedIsBox ? Pose.Nest : sitting ? Pose.Boxed : Pose.BoxNap, stay);
                    }
                    else if (wall != 0) { FaceLeft = wallSide < 0; Enter(Pose.Climb, 0); }
                    else Enter(Pose.Sit, 3 + rng.NextDouble() * 6);
                }
                return;
            }

            if (Pose == Pose.Type && !Typing && Time > 1.5) { Enter(Pose.Sit, 2 + rng.NextDouble() * 3); return; }
            if (!Calm && Pose == Pose.Sit && Interested(dt, half, scale)) return;
            if (Time >= stateLength) ChooseNext(ledges, minX, maxX, scale);
        }

        void Fly(double dt, IReadOnlyList<Ledge> ledges, double half, double minX, double maxX, double scale)
        {
            double before = Feet;
            if (Pose == Pose.Parachute)
            {
                vy += (70 * scale - vy) * Math.Min(1, dt * 5);      // brakes to a gentle float
                vx -= vx * Math.Min(1, dt * 1.5);
                X += (vx + Math.Sin(Time * 2) * 14 * scale) * dt;
            }
            else
            {
                vy += 900 * scale * dt;
                X += vx * dt;
            }
            X = Clamp(X, minX, maxX);
            Feet += vy * dt;
            if (vy <= 0) return;
            if (Pose == Pose.Leap) Enter(Pose.Dive, 0);

            var under = ledges.Where(l => Over(l, X + half)).ToList();
            var crossed = under.Where(l => l.Y >= before - 0.5 && l.Y <= Feet).OrderBy(l => l.Y).FirstOrDefault();
            var below = under.Where(l => l.Y >= Feet).OrderBy(l => l.Y).FirstOrDefault();
            // With nothing left below her, she comes back up to the lowest surface there is.
            if (crossed == null && below == null) crossed = under.OrderByDescending(l => l.Y).FirstOrDefault();

            if (crossed != null)
            {
                ground = crossed; Feet = crossed.Y;
                if (hopping) Enter(Pose.Crouch, 0.2); else Enter(Pose.Sit, 2 + rng.NextDouble() * 3);
            }
            else if (Pose == Pose.Fall && !hopping && below != null && Time > 0.25 && below.Y - Feet > 60 * scale) Enter(Pose.Parachute, 0);
        }

        /// <summary>Scrambles up the side of a window, then hops onto its top.</summary>
        void Climb(double dt, IReadOnlyList<Ledge> ledges, double half, double scale)
        {
            var top = ledges.FirstOrDefault(l => l.Id == wall && (wallSide > 0 ? l.Left <= l.Origin : l.Right >= l.End));
            if (top == null || top.Y > Feet + 10 * scale)          // closed, covered, or moved out from under her paws
            {
                vx = vy = 0; Forget(); hopping = false; ground = null;
                Enter(Pose.Fall, 0);
                return;
            }
            double edge = wallSide > 0 ? top.Left : top.Right;
            X = edge - wallSide * ClimbReach * scale - half;
            Feet -= 30 * scale * dt;
            if (Feet > top.Y + 6 * scale) return;
            Forget();
            Jump(top, X + half, edge + wallSide * Math.Min(half, (top.Right - top.Left) / 2), scale);
            Launch();
        }

        static bool Over(Ledge l, double middle) { return middle >= l.Left && middle <= l.Right; }

        /// <summary>Keeps her glued to what is under her, also when it moves. False when nothing is.</summary>
        bool Stand(IReadOnlyList<Ledge> ledges, double half, double scale)
        {
            if (Ride(ledges, half)) return true;
            // Onto a neighbouring surface at the same height.
            var next = ledges.Where(l => Over(l, X + half) && Math.Abs(l.Y - Feet) <= scale)
                             .OrderBy(l => Math.Abs(l.Y - Feet)).FirstOrDefault();
            if (next == null) return false;
            ground = next; Feet = next.Y;
            return true;
        }

        /// <summary>Moves her along with the surface she was on. False when she is no longer over it.</summary>
        bool Ride(IReadOnlyList<Ledge> ledges, double half)
        {
            if (ground == null) return false;
            var same = ledges.Where(l => l.Id == ground.Id).ToList();
            if (same.Count == 0) return false;
            double moved = same[0].Origin - ground.Origin;
            var still = same.FirstOrDefault(l => Over(l, X + moved + half));
            if (still == null) return false;
            X += moved; targetX += moved;
            ground = still; Feet = still.Y;
            return true;
        }

        /// <summary>True while the window she is on is still there, only behind another one.</summary>
        bool Cling(double half) { return Covered != null && ground != null && ground.Id > 0 && Ride(Covered, half); }

        /// <summary>Chases the ball of yarn when it is at her level, and bats it away when she reaches it. While you work she wakes up for it.</summary>
        bool Play(double half, double scale)
        {
            if (Pose == Pose.Stretch || Asleep && (!Focus || Away) || Math.Abs(Toy.Y - Feet) > 40 * scale) return false;
            double gap = Toy.X - (X + half);
            if (Toy.Runs) Toy.Flee(X + half, scale);
            if (Math.Abs(gap) <= 27 * scale)            // just over half of her, or she can't reach a screen's corner
            {
                FaceLeft = gap < 0;
                if (Toy.Runs)
                {
                    if (!Toy.Catch(gap < 0 ? -1 : 1, scale)) { Forget(); Enter(Pose.Crouch, 0.5); }      // it slips away
                    else { Forget(); Enter(Pose.Happy, 3); }
                    return true;
                }
                Toy.Bat((gap < 0 ? -1 : 1) * (120 + rng.NextDouble() * 130) * scale, -(120 + rng.NextDouble() * 100) * scale);
                Forget();
                Enter(Pose.Crouch, 0.5);
                return true;
            }
            Forget();
            if (Pose != Pose.Walk) WalkTo(Toy.X - half);
            else { targetX = Toy.X - half; FaceLeft = gap < 0; }
            return false;           // let the walking code move her
        }

        /// <summary>Runs along under the laser dot, and jumps on it when it holds still.</summary>
        bool Chase(double dt, double half, double scale)
        {
            bool moved = Math.Abs(LaserX - lastLaserX) > 3 * scale;
            if (moved) lastLaserX = LaserX;
            laserStill = moved ? 0 : laserStill + dt;
            if (Pose == Pose.Stretch) return false;
            double gap = LaserX - (X + half);
            Forget();
            if (Math.Abs(gap) > 40 * scale)
            {
                if (Pose != Pose.Walk) WalkTo(LaserX - half);
                else { targetX = LaserX - half; FaceLeft = gap < 0; }
                return false;           // let the walking code move her
            }
            if (Pose != Pose.Sit) Enter(Pose.Sit, 1);
            if (Math.Abs(gap) > 4 * scale) FaceLeft = gap < 0;
            if (Time > .7 && laserStill > .5) Jump(ground, X + half, Clamp(LaserX, ground.Left, ground.Right), scale);
            return true;
        }

        /// <summary>Goes to the treat, wherever it fell, and eats it.</summary>
        bool Dine(IReadOnlyList<Ledge> ledges, double half, double minX, double maxX, double scale)
        {
            if (Pose == Pose.Eat)
            {
                Toy.Bites = (int)Time;
                if (Toy.Bites >= 3) { Enter(Pose.Happy, 3); Did?.Invoke(Toy.Golden ? Deed.Feasted : Deed.Ate); }
                return true;
            }
            if (Pose == Pose.Stretch || Toy.Bites > 0) return false;       // the other cat got there first
            Forget();
            double middle = X + half, gap = Toy.X - middle, side = gap < 0 ? -1 : 1;
            double to = Clamp(Toy.X - side * 20 * scale - half, minX, maxX);        // it should lie under her nose
            if (Math.Abs(Toy.Y - Feet) > scale)
            {
                var under = ledges.FirstOrDefault(l => Over(l, Toy.X) && Math.Abs(l.Y - Toy.Y) <= 1);
                if (under == null || Calm) return false;                    // still falling, or too far to go without a jump
                if (Math.Abs(gap) <= 200 * scale) { Jump(under, middle, Clamp(to + half, under.Left, under.Right), scale); return true; }
            }
            else if (Math.Abs(to - X) <= 2 * scale) { FaceLeft = side < 0; Enter(Pose.Eat, 3.1); return true; }
            if (Pose != Pose.Walk) WalkTo(to);
            else { targetX = to; FaceLeft = to < X; }
            return false;               // let the walking code move her
        }

        /// <summary>A mouse that rests near her gets stalked, then pounced on.</summary>
        bool Interested(double dt, double half, double scale)
        {
            if (double.IsNaN(MouseX)) return false;
            bool moved = Math.Abs(MouseX - lastMouseX) + Math.Abs(MouseY - lastMouseY) > 5 * scale;
            lastMouseX = MouseX; lastMouseY = MouseY;
            double gap = MouseX - (X + half), up = Feet - MouseY;
            bool near = Math.Abs(gap) > 30 * scale && Math.Abs(gap) < 200 * scale && up > -20 * scale && up < 80 * scale
                        && MouseX >= ground.Left && MouseX <= ground.Right;
            stillFor = near && !moved ? stillFor + dt : 0;
            if (stillFor < 2 || pounceRest > 0) return false;
            stillFor = 0; pounceRest = 45;
            FaceLeft = gap < 0;
            Enter(Pose.Stalk, 1.5);
            return true;
        }

        void ChooseNext(IReadOnlyList<Ledge> ledges, double minX, double maxX, double scale)
        {
            if (meowNext) { Meow(6); return; }
            if (Asleep && stateLength >= 240) { Enter(Pose.Stretch, 2.5); return; }
            if (Pose != Pose.Sit) { Enter(Pose.Sit, 3 + rng.NextDouble() * 6); return; }
            if (Hot && rng.NextDouble() < .35) { Enter(Pose.Pant, 4 + rng.NextDouble() * 3); return; }
            if (Sleepy && rng.NextDouble() < .25) { Enter(Pose.Yawn, 2.5); return; }
            if (Calm)
            {
                double c = rng.NextDouble();
                if (c < .2) Enter(Pose.Groom, 3 + rng.NextDouble() * 3);
                else if (c < .4) Enter(Pose.Sleep, 60 + rng.NextDouble() * 120);
                else if (c < .42) LongNap(240 + rng.NextDouble() * 360, scale);
                else Enter(Pose.Sit, 10 + rng.NextDouble() * 15);
                return;
            }
            if (Typing && rng.NextDouble() < .4) { Enter(Pose.Type, 6 + rng.NextDouble() * 8); return; }
            if (Friend != null && rng.NextDouble() < .15 && TryVisit(minX, maxX, scale)) return;
            if (BedIsBox && BedIsNear(scale) && rng.NextDouble() < .06)
            {
                WalkTo(BedX - CatArt.W * scale / 2);
                toBed = 20 + rng.NextDouble() * 40; peek = true;
                return;
            }
            if (Fondness > 0 && rng.NextDouble() < .012 * Fondness && Come(Plan.Come, scale)) return;
            double r = rng.NextDouble();
            if (r < 0.08 && TryClimb(ledges, scale)) return;
            if (r < 0.18 && TryHop(ledges, scale)) return;
            if (r < 0.48)
            {
                double d = (40 + rng.NextDouble() * 200) * scale;
                bool left = rng.Next(2) == 0;
                if (left && X - d < minX) left = false;
                else if (!left && X + d > maxX) left = true;
                double to = X + (left ? -d : d), half = CatArt.W * scale / 2;
                // On a window she mostly stops at the edge, and now and then walks right off it.
                if (ground != null && ground.Id > 0 && rng.NextDouble() < 0.75) to = Clamp(to, ground.Left - half, ground.Right - half);
                WalkTo(to);
            }
            else if (r < 0.68) Enter(Pose.Groom, 3 + rng.NextDouble() * 3);
            else if (r < 0.72) Meow();
            else if (r < 0.79) Enter(Pose.Sleep, 20 + rng.NextDouble() * 40);      // short nap
            else if (r < 0.795) LongNap(240 + rng.NextDouble() * 360, scale);   // long nap, about one an hour
            else Enter(Pose.Sit, 4 + rng.NextDouble() * 6);
        }

        /// <summary>In her bed when it is on this taskbar and free, else on the spot.</summary>
        void LongNap(double length, double scale)
        {
            if (!BedIsNear(scale)) { Enter(Pose.Sleep, length); return; }
            WalkTo(BedX - CatArt.W * scale / 2);
            toBed = length;
        }

        bool BedIsNear(double scale) { return ground != null && ground.Id < 0 && !BedTaken && !double.IsNaN(BedX) && Math.Abs(BedY - Feet) <= scale; }

        void Forget() { wall = 0; toBed = 0; peek = outing = false; plan = Plan.None; running = false; }

        /// <summary>Walks up to the mouse, when it is somewhere above what she is on.</summary>
        bool Come(Plan why, double scale)
        {
            if (ground == null || double.IsNaN(MouseX) || MouseX < ground.Left || MouseX > ground.Right) return false;
            double half = CatArt.W * scale / 2, gap = MouseX - (X + half);
            if (Math.Abs(gap) < 60 * scale || Math.Abs(gap) > 900 * scale) return false;
            WalkTo(MouseX - (gap < 0 ? -1 : 1) * 36 * scale - half);        // stops next to it, not under it
            plan = why; running = why == Plan.Greet;
            return true;
        }

        /// <summary>Good morning.</summary>
        /// <returns>False when she is busy: try again later.</returns>
        public bool Greet()
        {
            if (ground == null || Pose != Pose.Sit) return false;
            if (Calm || !Come(Plan.Greet, lastScale)) Meow(3);
            return true;
        }

        /// <summary>Something went well: she runs to and fro, and is happy. A calm cat is only happy.</summary>
        /// <returns>False when she is busy: try again later.</returns>
        public bool Celebrate()
        {
            if (ground == null || InAir || Pose == Pose.Stretch || Pose == Pose.Meow || Pose == Pose.Eat || Pose == Pose.Happy || Pose == Pose.Crouch) return false;
            Forget();
            if (Calm) { Enter(Pose.Happy, 5); return true; }
            home = X; laps = 4;
            Dash();
            return true;
        }

        void Dash()
        {
            double half = CatArt.W * lastScale / 2, to = laps == 1 ? home : home + (laps % 2 == 0 ? 60 : -60) * lastScale;
            WalkTo(Clamp(to, ground.Left - half, ground.Right - half));
            plan = Plan.Celebrate; running = true;
        }

        /// <summary>The time is up: she wakes, stretches and tells you.</summary>
        public void Wake()
        {
            focusNap = awayNap = false;
            if (InAir) return;
            Forget();
            Enter(Pose.Stretch, 2.5);
            meowNext = true;
        }

        /// <summary>The other cat is on the same surface, and not in the middle of something.</summary>
        bool FriendIsFree
        {
            get
            {
                return Friend != null && ground != null && Friend.ground != null && Friend.ground.Id == ground.Id
                       && (Friend.Pose == Pose.Sit || Friend.Pose == Pose.Groom || Friend.Pose == Pose.Sleep);
            }
        }

        /// <summary>Walks over to the other cat, to wash, sleep or play together.</summary>
        bool TryVisit(double minX, double maxX, double scale)
        {
            if (!FriendIsFree || Math.Abs(Friend.X - X) > 700 * scale) return false;
            double half = CatArt.W * scale / 2, beside = 36 * scale;
            minX = Math.Max(minX, ground.Left - half); maxX = Math.Min(maxX, ground.Right - half);
            double to = Friend.X + (X < Friend.X ? -beside : beside);
            if (to < minX || to > maxX) to = 2 * Friend.X - to;             // no room on this side of her
            if (to < minX || to > maxX) return false;
            WalkTo(to);
            plan = Friend.Asleep ? Plan.Nap : (Plan)(1 + rng.Next(3));
            return true;
        }

        void Meet(double minX, double maxX, double scale)
        {
            var what = plan;
            Forget();
            if (what == Plan.Celebrate) { if (--laps > 0) Dash(); else Enter(Pose.Happy, 4); return; }
            if (what == Plan.Come || what == Plan.Greet)
            {
                if (!double.IsNaN(MouseX)) FaceLeft = MouseX < X + CatArt.W * scale / 2;
                if (what == Plan.Greet) Meow(3); else Enter(Pose.Sit, 5 + rng.NextDouble() * 5);
                return;
            }
            if (!FriendIsFree || Math.Abs(Friend.X - X) > 50 * scale) { Enter(Pose.Sit, 3); return; }      // she has gone
            FaceLeft = Friend.X < X;
            if (what == Plan.Nap)
            {
                double length = 30 + rng.NextDouble() * 60;
                Enter(Pose.Sleep, length);
                Friend.Enter(Pose.Sleep, length + 3);
                return;
            }
            Friend.FaceLeft = !FaceLeft;
            if (what == Plan.Chase)
            {
                double away = FaceLeft ? -1 : 1, half = CatArt.W * scale / 2;
                double end = Clamp(Friend.X + away * (150 + rng.NextDouble() * 250) * scale, Math.Max(minX, ground.Left - half), Math.Min(maxX, ground.Right - half));
                if (Math.Abs(end - Friend.X) > 80 * scale)
                {
                    Friend.WalkTo(end); Friend.running = true;
                    WalkTo(end - away * 36 * scale); running = true;
                    return;
                }
            }
            Enter(Pose.Groom, 6);
            Friend.Enter(Pose.Groom, 5);
        }

        /// <summary>Jumps to another surface within reach, higher or lower.</summary>
        bool TryHop(IReadOnlyList<Ledge> ledges, double scale, bool nearest = false)
        {
            double half = CatArt.W * scale / 2, middle = X + half;
            var near = ledges.Where(l => Math.Abs(l.Y - Feet) > scale && l.Right - l.Left >= 2 * half
                                         && Math.Abs(Clamp(middle, l.Left + half, l.Right - half) - middle) <= 300 * scale).ToList();
            if (near.Count == 0) return false;

            var to = nearest ? near.OrderBy(l => Math.Abs(l.Y - Feet)).First() : near[rng.Next(near.Count)];
            Jump(to, middle, Clamp(middle, to.Left + half, to.Right - half), scale);
            return true;
        }

        /// <summary>Heads for the side of a higher window that reaches down to where she is.</summary>
        bool TryClimb(IReadOnlyList<Ledge> ledges, double scale)
        {
            if (ground == null) return false;
            double half = CatArt.W * scale / 2, middle = X + half;
            var sides = new List<(long id, int side, double at)>();
            foreach (var l in ledges)
            {
                if (l.Id <= 0 || l.Y > Feet - 40 * scale || l.Bottom < Feet - 40 * scale) continue;
                if (l.Left <= l.Origin) sides.Add((l.Id, 1, l.Left - ClimbReach * scale));
                if (l.Right >= l.End) sides.Add((l.Id, -1, l.Right + ClimbReach * scale));
            }
            sides.RemoveAll(s => s.at < ground.Left || s.at > ground.Right || Math.Abs(s.at - middle) > 300 * scale);
            if (sides.Count == 0) return false;

            var to = sides[rng.Next(sides.Count)];
            WalkTo(to.at - half);
            wall = to.id; wallSide = to.side;
            return true;
        }

        /// <summary>Crouches, ready to leap so as to come down on <paramref name="to"/>.</summary>
        void Jump(Ledge to, double middle, double landing, double scale)
        {
            double g = 900 * scale, apex = Math.Min(Feet, to.Y) - 30 * scale;
            vy = -Math.Sqrt(2 * g * (Feet - apex));
            double airTime = -vy / g + Math.Sqrt(2 * (to.Y - apex) / g);
            vx = (landing - middle) / airTime;
            FaceLeft = vx < 0;
            Enter(Pose.Crouch, 0.35);
            launch = true;
        }

        void Launch()
        {
            ground = null; hopping = true;
            Enter(Pose.Leap, 0);
        }

        public bool Asleep { get { return Pose == Pose.Sleep || Pose == Pose.Nest || Pose == Pose.BoxNap; } }
        /// <summary>She is in her bed or box, which is then part of her own picture.</summary>
        public bool InBed { get { return Pose == Pose.Nest || Pose == Pose.Boxed || Pose == Pose.BoxNap; } }
        /// <summary>She stays where she is, and only breathes and blinks.</summary>
        public bool Still { get { return Pose == Pose.Sit || Pose == Pose.Boxed || Asleep; } }
        /// <summary>She is on a window, which somebody may move.</summary>
        public bool OnWindow { get { return ground != null && ground.Id > 0; } }
        public bool InAir { get { return Pose == Pose.Held || Pose == Pose.Fall || Pose == Pose.Parachute || Pose == Pose.Leap || Pose == Pose.Dive || Pose == Pose.Climb; } }

        void WalkTo(double x)
        {
            if (InAir) return;
            Forget();
            targetX = x;
            FaceLeft = x < X;
            Enter(Pose.Walk, 0);
        }

        /// <summary>A walk you send her on. She finishes it, also while you work.</summary>
        public void Stroll(double x) { if (InAir) return; WalkTo(x); outing = true; }

        public void Pet() { if (InAir) return; Enter(Pose.Happy, 3); Did?.Invoke(Deed.Petted); }
        public void Meow(double seconds = 2) { if (!InAir) Enter(Pose.Meow, seconds); }
        public void Nap(bool longNap, double scale)
        {
            if (InAir) return;
            Forget();
            if (longNap) LongNap(600, scale); else Enter(Pose.Sleep, 30);
        }
        public void PickUp() { ground = null; Forget(); Enter(Pose.Held, 0); }

        public void Drop(double throwX, double throwY, double scale)
        {
            double max = 500 * scale;
            vx = Clamp(throwX, -max, max);
            vy = Clamp(throwY, -max, max);
            ground = null; hopping = false;
            Enter(Pose.Fall, 0);
        }

        void Enter(Pose pose, double length) { Pose = pose; Time = 0; stateLength = length; launch = false; meowNext = false; }

        static double Clamp(double v, double lo, double hi) { return Math.Max(lo, Math.Min(Math.Max(lo, hi), v)); }
    }
}
