using System;
using System.Linq;
using System.Collections.Generic;

namespace TaskbarKitty
{
    public enum Pose { Sit, Walk, Sleep, Groom, Happy, Held, Fall, Parachute, Leap, Dive, Crouch, Climb, Stalk, Stretch, Meow, Eat, Nest, Yawn, Pant, Type, Boxed, BoxNap, Run }

    /// <summary>The things around her that have a window of their own.</summary>
    public enum Thing { Yarn, Treat, Laser, Bed, Mouse, Box, Fish, Gift, Crown, Hat }

    public enum Hat { None, Winter, Summer, Autumn, Witch, Party, Bow, Crown, Wreath, Cap }

    public static class Season
    {
        public static readonly string[] Names = { "Winter", "Spring", "Summer", "Autumn" };
        /// <summary>Which of the <see cref="Names"/> it is.</summary>
        public static int Of(DateTime day) { return day.Month % 12 / 3; }

        /// <summary>The hat for the time of year. Spring is bareheaded.</summary>
        /// <param name="born">The day she moved in. She celebrates it every year after that.</param>
        public static Hat HatFor(DateTime day, DateTime born)
        {
            int m = day.Month;
            if (m == born.Month && day.Day == born.Day && day.Year > born.Year) return Hat.Party;
            if (m == 12 && day.Day == 31 || m == 1 && day.Day == 1) return Hat.Party;
            if (m == 10 && day.Day >= 25) return Hat.Witch;
            return new[] { Hat.Winter, Hat.None, Hat.Summer, Hat.Autumn }[Of(day)];
        }
    }

    /// <summary>
    /// Draws the cat into a pixel buffer. Every pose is one complete drawing from the sheet; only breathing, blinking,
    /// licking and small steps are added. No Windows code here, so it can be previewed anywhere.
    /// </summary>
    public sealed class CatArt
    {
        /// <summary>The cat fits in W x CatH units. Sky is the room above her for the parachute, at negative y.</summary>
        public const int W = 52, CatH = 48, Sky = 28, H = CatH + Sky;
        /// <summary>
        /// How large she is, in quarters of a pixel for each unit. W and H are both fours, so that every step is a whole number of pixels
        /// and her paws stay sharp on the taskbar.
        /// </summary>
        public const int Smallest = 4, Normal = 8, Largest = 16;
        /// <summary>Pixels per unit, for a size on a screen where Windows makes everything this much larger.</summary>
        public static double Scale(int size, double zoom = 1) { return Math.Max(Smallest, Math.Round(size * zoom)) / 4; }
        /// <summary>What the size was called before it was a slider: 0 small, 1 normal, 2 big.</summary>
        public static int SizeWas(int old) { return (old + 1) * 4; }

        const double Ground = CatH + .15;           // just enough for the paws to touch the taskbar
        const uint White = 0xFFFFFFFF, Heart = 0xFFE0506A;

        Canvas c;
        bool guest;                 // somebody else's cat, not the built-in tabby
        bool scarf;                 // she wears one

        /// <summary>The tabby, then every extra sheet built in or found in the cats folder.</summary>
        public static string[] Cats { get; private set; } = Sprites.Names();

        /// <summary>A name that others know as well, or empty for a cat of your own.</summary>
        public static string KnownLook(int cat) { return cat >= 0 && cat < Cats.Length && Array.IndexOf(Sprites.Everybodys, Cats[cat]) >= 0 ? Cats[cat] : ""; }
        /// <summary>The cat somebody else has. One that isn't here is the tabby.</summary>
        public static int Look(string name) { return Array.IndexOf(Sprites.Everybodys, name) >= 0 ? Math.Max(0, Array.IndexOf(Cats, name)) : 0; }
        /// <summary>What a second cat looks like until you choose: another one of your own, or else the next.</summary>
        public static int Beside(int cat) { int own = Sprites.Everybodys.Length; return cat == 0 && Cats.Length > own ? own : (cat + 1) % Cats.Length; }

        /// <summary>A friend's cat, asleep. Not all of them breathe at the same time.</summary>
        public uint[] Render(Friend friend, int place, double time, double scale) { return Render(Pose.Sleep, 3.5 + (time + place) % 3.5, false, (Hat)friend.Hat, scale, Look(friend.Look)); }
        /// <summary>How much smaller visitors are, and how far apart they lie.</summary>
        public static int VisitorSize(int size) { return Math.Max(Smallest, (int)Math.Round(size * .6)); }
        public const int Between = 44;
        /// <summary>How far to the left the visitors lie. The ones you study together with lie close.</summary>
        public static int Spot(System.Collections.Generic.List<Friend> here, int which)
        {
            int at = 0;
            for (int i = 1; i <= which; i++) at += here[i - 1].Together && here[i].Together ? 34 : Between;
            return at;
        }

        /// <summary>Looks in the folder for other people's cats.</summary>
        /// <returns>Null when nothing changed since last time, else what was wrong with the ones left out.</returns>
        public static string[] FindCats(string folder)
        {
            var wrong = Sprites.Find(folder);
            if (wrong != null) { Cats = Sprites.Names(); drawn.Clear(); }
            return wrong;
        }

        /// <summary>Puts what somebody needs to make a cat in the folder.</summary>
        public static void WriteTemplate(string folder)
        {
            string template = System.IO.Path.Combine(folder, "Template");
            System.IO.Directory.CreateDirectory(template);
            using (var from = Sprites.OpenTabby())
            using (var to = System.IO.File.Create(System.IO.Path.Combine(template, "Loewie.png"))) from.CopyTo(to);
            System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "How to add a cat.txt"), string.Join(Environment.NewLine,
                "1. Copy Template/Loewie.png into this folder and give it the cat's name, such as Luna.png.",
                "2. Replace each drawing with the new cat's. Keep every drawing in the same place, the same size and facing the same way. The whole picture can be larger or smaller, as long as it keeps its shape.",
                "3. Save it as an ordinary 8-bit PNG with a see-through background.",
                "4. Right-click the cat, open Taskbar Kitty and choose the new one under Looks. There is no need to restart.", ""));
        }

        /// <summary>Pictures a second. Enough for a cat, and it keeps the app close to idle.</summary>
        const int Fps = 12;
        /// <summary>Walking takes more, or her paws slide between one picture and the next.</summary>
        const int WalkFps = 24;
        /// <summary>For every second a walk over the same distance takes. She runs two or three times as fast, and so do the pictures.</summary>
        const int RunFps = 14;

        // Finished pictures, shared by both cats.
        // shortcut: thrown away all at once when full, which the largest cats on a 200% screen will reach. Drop the oldest first if that ever stutters.
        const int MostPixels = 12 << 20;        // 48 MB
        static readonly Dictionary<(Pose, int, bool, Hat, double, int, Dress), uint[]> drawn = new Dictionary<(Pose, int, bool, Hat, double, int, Dress), uint[]>();

        /// <summary>The picture for this moment. Every movement repeats after a whole number of pictures, so most are drawn only once.</summary>
        /// <param name="t">Seconds spent in this pose.</param>
        /// <param name="scale">Screen pixels per unit, in quarters.</param>
        /// <returns>ARGB pixels, W * scale wide and H * scale high. Shared: don't change them.</returns>
        public uint[] Render(Pose pose, double t, bool faceLeft, Hat hat, double scale, int cat = 0, Dress dress = Dress.None)
        {
            int frame = Frame(pose, (int)(t * Rate(pose) + 1e-6));
            var key = (pose, frame, faceLeft, hat, scale, cat, dress);
            if (drawn.TryGetValue(key, out var px)) return px;
            px = Draw(pose, (double)frame / Rate(pose), faceLeft, hat, scale, cat, dress);
            if ((drawn.Count + 1L) * px.Length > MostPixels) drawn.Clear();
            return drawn[key] = px;
        }

        static int Rate(Pose pose) { return pose == Pose.Walk ? WalkFps : pose == Pose.Run ? RunFps : Fps; }

        /// <summary>The first picture that looks the same as this one.</summary>
        static int Frame(Pose pose, int f)
        {
            switch (pose)
            {
                case Pose.Walk: return f % Strides;
                case Pose.Run: return f % Bounds;
                case Pose.Climb: return f % 8;
                case Pose.Eat: return Math.Min(f, 36);
                case Pose.Fall: return f % 8;
                case Pose.Groom: return f % 12;
                case Pose.Held: return f % 15;
                case Pose.Happy: return f % 18;
                case Pose.Stretch: return Math.Min(f, 30);
                case Pose.Leap: case Pose.Dive: case Pose.Crouch: return 0;
                case Pose.Stalk: return f % 6;
                case Pose.Parachute: return f;                          // over too soon to repeat
                // settles down, then curls up, and rolls over now and then: one breath of each
                case Pose.Sleep: return f < 42 ? f : (f % 600 > 324 ? 84 : 42) + f % 42;
                case Pose.Yawn: return Math.Min(f, 30);
                case Pose.Pant: return f % 6;
                case Pose.Type: return f % 6;
                case Pose.Nest: case Pose.BoxNap: return f < 42 ? f : 42 + f % 42;        // no room to roll over
                default: return f % 48;
            }
        }

        uint[] Draw(Pose pose, double t, bool faceLeft, Hat hat, double scale, int cat, Dress dress)
        {
            if (c == null || c.K != scale) c = new Canvas(scale); else c.Clear();
            c.Sheet = Sprites.Of(cat);
            guest = cat != 0;
            scarf = dress == Dress.Scarf;
            var shelter = dress == Dress.Umbrella ? Shelter(pose) : null;
            if (shelter != null) DrawPole(shelter);

            switch (pose)
            {
                case Pose.Walk: DrawWalk(t, hat, false); break;
                case Pose.Run: DrawWalk(t, hat, true); break;
                case Pose.Sleep: DrawSleep(t, hat, 0); break;
                case Pose.Nest: DrawBed(false, Cushion); DrawSleep(t, hat, 4.6); DrawBed(true, Cushion); break;
                case Pose.Groom: DrawGroom(t, hat); break;
                case Pose.Happy: DrawHappy(t, hat); break;
                case Pose.Held: DrawSitting(t, hat, Math.Sin(t * Math.PI * 1.6) * 5); break;
                case Pose.Fall: DrawSitting(t, hat, Math.Sin(t * Math.PI * 3) * 5); break;
                case Pose.Parachute: DrawFloating(t, hat); break;
                case Pose.Leap: DrawSide(hat, -24, 16, .9, 38); break;
                case Pose.Dive: DrawSide(hat, 24, 16, .9, 24); break;
                case Pose.Crouch: DrawLow(0, hat); break;
                case Pose.Stalk: DrawLow(t, hat); break;
                case Pose.Climb: DrawSide(hat, -90, 25, .95, 0, t * Math.PI * 3, 17); break;
                case Pose.Eat: DrawGroom(t, hat, Math.Min(3, (int)t)); break;
                case Pose.Stretch: case Pose.Yawn: DrawSitting(t, hat, 0, Math.Sin(Math.PI * Math.Min(1, t / 2.5))); break;
                case Pose.Type: DrawTyping(t, hat); break;
                case Pose.Boxed: DrawBox(false); DrawLow(0, hat, 5); DrawBox(true); break;
                case Pose.BoxNap: DrawBox(false); DrawSleep(t, hat, 5, .84); DrawBox(true); break;
                case Pose.Pant: DrawSitting(t, hat, 0, 0, .75 + .25 * Math.Sin(t * Math.PI * 4)); break;
                default: DrawSitting(t, hat, 0); break;
            }

            if (shelter != null) DrawUmbrella(shelter);
            if (faceLeft) c.Mirror();
            if (pose == Pose.Sleep || pose == Pose.Nest || pose == Pose.BoxNap) DrawZs(t, faceLeft);
            if (pose == Pose.Happy) DrawHearts(t);
            if (pose == Pose.Meow) DrawMeow(faceLeft, hat);
            return c.ToPixels();
        }

        // ---- poses. Points are in sheet pixels, measured on the drawing itself ----

        /// <param name="swing">Degrees she swings by the scruff of her neck when she is off the ground.</param>
        /// <param name="yawn">How far her mouth is open, 0 to 1.</param>
        /// <param name="pant">How far her tongue is out, 0 to 1.</param>
        void DrawSitting(double t, Hat hat, double swing, double yawn = 0, double pant = 0, Bend legs = null)
        {
            var p = Sprites.Sitting;
            const double x = 25, neckX = 160, neckY = 115;
            double left = x - p.W / 2.0 / Part.Density, neck = Ground - (p.H - neckY) / Part.Density;
            // look a little further down for the colour, so that the chest rises gently and the paws stay put
            double breath = Math.Sin(t * Math.PI / 2) * .9;
            Bend breathe = legs ?? (swing != 0 ? (Bend)null : (ref double u, ref double v) => v += breath * Math.Max(0, Math.Min(1, (p.H - v) / (p.H - neckY))));
            c.Sprite(p, neckX, neckY, left + neckX / Part.Density, neck, swing, 1, 1, breathe);
            // the lids and the hat hang from the same point as the drawing, so everything moves together
            if (yawn > .3 || pant == 0 && t % 4 > 3.8) c.Sprite(Sprites.Lids, neckX - 113, neckY - 57, left + neckX / Part.Density, neck, swing);
            if (yawn > .1) c.Sprite(Sprites.Yawning, 20, 4, left + 152 / Part.Density, neck + (98 - neckY) / Part.Density, 0, .95, yawn);
            if (pant > 0) c.Sprite(Sprites.Tongue, 12, 2, left + 152 / Part.Density, neck + (104 - neckY) / Part.Density, 0, 1, pant);
            Wear(hat, p, neckX, neckY, left + neckX / Part.Density, neck, swing, 163, 40, 0, 1);
        }

        /// <summary>Her front paws go up and down on a small keyboard, one after the other.</summary>
        void DrawTyping(double t, Hat hat)
        {
            var p = Sprites.Sitting;
            c.Sprite(Sprites.Keyboard, 58, 24, 25 + (174 - p.W / 2.0) / Part.Density, Ground);
            DrawSitting(1, hat, 0, 0, 0, (ref double u, ref double v) =>
            {
                double low = Math.Max(0, Math.Min(1, (v - 235) / 70));
                if (low <= 0 || u < 131) return;                    // the tail stays where it is
                double up = Math.Max(0, Math.Sin(t * Math.PI * 4 + (u < 174 ? 0 : Math.PI)));
                v += (10 + 15 * up) * low;
            });
        }

        void DrawHappy(double t, Hat hat)
        {
            var p = Sprites.Petted;
            double lean = Math.Sin(t * Math.PI * 4 / 3) * 2, x = 25;
            c.Sprite(p, p.W / 2.0, p.H, x, Ground, 0, 1.08, 1, (ref double u, ref double v) => u -= lean * 3 * Math.Max(0, 1 - v / 260));
            double shift = lean * 3 * Math.Max(0, 1 - 50 / 260.0);
            Wear(hat, p, p.W / 2.0, p.H, x, Ground, 0, 126 + shift, 52, -9, 1.08);
        }

        /// <param name="bites">When she is eating: how much of the biscuit in her paw is gone.</param>
        void DrawGroom(double t, Hat hat, int bites = 3)
        {
            var p = Sprites.Washing;
            double nod = Math.Sin(t * Math.PI * 2) * 2.5;
            Func<double, double> much = v => Math.Max(0, Math.Min(1, (190 - v) / 70));      // the head nods, the body stays
            c.Sprite(p, p.W / 2.0, p.H, 25, Ground, 0, 1.06, 1, (ref double u, ref double v) => v -= nod * much(v));
            if (bites < 3) c.Sprite(Sprites.Biscuit, 8 + bites * 6, 20, 25 + (180 - p.W / 2.0) * 1.06 / Part.Density, Ground - (p.H - 136) * 1.06 / Part.Density, -12, .75 * (1 - bites * .18));
            Wear(hat, p, p.W / 2.0, p.H, 25, Ground, 0, 203, 46 + nod, 13, 1.06);
        }

        /// <param name="up">How far above the ground she lies.</param>
        void DrawSleep(double t, Hat hat, double up, double size = 1)
        {
            double breath = 1 + Math.Sin(t * Math.PI * 2 / 3.5) * .012;
            Part p; double hx, hy, turn;
            if (t < 3.5) { p = Sprites.Loaf; hx = 97; hy = 45; turn = 0; }                    // settles down first
            else if (t >= 7) { p = Sprites.Stretched; hx = 314; hy = 47; turn = 16; }  // rolls over now and then
            else if (hat == Hat.Winter && !guest) { p = Sprites.CurledHat; hx = hy = turn = 0; }
            else { p = Sprites.Curled; hx = 250; hy = 90; turn = 32; }
            c.Sprite(p, p.W / 2.0, p.H, 26, Ground - up, 0, size, breath);
            if (p != Sprites.CurledHat) Wear(hat, p, p.W / 2.0, p.H, 26, Ground - up, 0, hx, p.H + (hy - p.H) * breath, turn, size);
        }

        /// <summary>Pictures in one round of her four legs, and the part of it each paw is on the ground.</summary>
        const int Strides = 24, Bounds = 16;
        const double Planted = .62, Bounding = .26;
        /// <summary>How fast she walks, in units a second. Her paws are drawn to stand still on the ground at this speed.</summary>
        public const double WalkSpeed = 22;

        // The joints of her two near legs on the drawing: hip, knee, heel, paw, toes; and shoulder, elbow, wrist, paw, toes.
        // The far legs are the same ones again, in the shade.
        static readonly double[] HindX = { 106, 98, 69, 72, 92 }, HindY = { 96, 146, 168, 203, 206 };
        static readonly double[] ForeX = { 262, 254, 255, 257, 279 }, ForeY = { 98, 140, 178, 205, 208 };

        /// <param name="run">She bounds: her hind legs push off, she stretches out in the air, lands on her front legs and gathers her hind legs under her.</param>
        void DrawWalk(double t, Hat hat, bool run)
        {
            var p = Sprites.Walking;
            double round = run ? t * RunFps / Bounds : t * WalkFps / Strides, turn = round * Math.PI * 2;
            // 1 when all her legs are together under her, -1 when she is stretched out
            double gather = run ? Math.Cos(turn - .95 * Math.PI * 2) : 0, hips, chest, high = 0;
            if (run)
            {
                high = 9 * Math.Cos(turn * 2 - .45 * Math.PI * 4);          // twice in the air: stretched out, and gathered
                hips = 3 - high + 6 * Math.Cos(turn - .2 * Math.PI * 2); chest = 3 - high + 6 * Math.Cos(turn - .72 * Math.PI * 2);
            }
            else
            {
                // her hips and her shoulders each rise as a leg passes under them, not at the same time
                hips = 4 - 4 * Math.Cos((round - .31) * Math.PI * 4); chest = 4 - 4 * Math.Cos((round - .56) * Math.PI * 4);
            }
            double hipsOn = gather * 15, chestOn = gather * -10;        // how far forward each end of her back is
            double raise = run ? .4 : 1, ears = run ? .32 : .05 * Math.Sin(turn * 2 - 1);
            Func<double, double> fore = u => Smooth((u - 100) / 170);
            // her back arches as she gathers, and her head stays steadier than her shoulders
            Func<double, double> sink = u => (hips + (chest - hips) * fore(u)) * (1 - .4 * Smooth((u - 290) / 60)) - gather * (gather > 0 ? 17 : 5) * Math.Sin(Math.PI * Math.Max(0, Math.Min(1, (u - 90) / 190)));
            Func<double, double> on = u => (hipsOn + (chestOn - hipsOn) * fore(u)) * Smooth((u + 20) / 110);
            Action<bool, double, bool> leg = (front, late, far) => DrawLeg(p, front, round + late, far, front ? chest : hips, front ? chestOn : hipsOn, run, Math.Max(0, high));

            leg(true, run ? .48 : .27, true);
            leg(false, run ? .88 : .5, true);
            // her tail
            double up = run ? .42 : .75, curl = run ? .0005 : .003, wave = run ? 13 : 10;
            c.Sprite(p, p.W / 2.0, p.H, 26, Ground, 0, 1, 1, (ref double u, ref double v) =>
            {
                double tail = Math.Max(0, 88 - u);
                // the wave runs down her tail and is largest at the tip
                v += tail * up + tail * tail * curl + wave * Math.Sin(turn - tail * .03) * tail * tail / 7744 - sink(u); u -= on(u);
            }, (u, v) => u > 100 || v > 108 && !Tail(u, v) ? 0 : 1);
            // her body and head, without legs
            c.Sprite(p, p.W / 2.0, p.H, 26, Ground, 0, 1, 1, (ref double u, ref double v) => { v -= sink(u); u -= on(u); RaiseHead(ref u, ref v, raise, ears); },
                (u, v) => u < 88 && (v < 90 || Tail(u, v)) ? 0 : Smooth((Belly(u) - v) / (u < 128 ? 8 : 4) + .5));
            leg(false, 0, false);
            leg(true, run ? .36 : .77, false);
            Wear(hat, p, p.W / 2.0, p.H, 26, Ground, 0, 368 + HeadX * raise + chestOn, 62 + HeadY * raise + sink(368), 12 - HeadTurn * raise, .92, raise, chestOn, sink(319));
        }

        /// <summary>How far down her body goes where a leg was cut away.</summary>
        static double Belly(double u)
        {
            double fur = Math.Sin(u * 1.9) + Math.Sin(u * .83);
            if (u < 128) return 96 + Math.Sqrt(Math.Max(0, 37 * 37 - (u - 106) * (u - 106)));
            if (u < 285) return 130 + 17 * Math.Sin(Math.Min(1, (u - 128) / 75) * Math.PI / 2) + fur;
            if (u < 343) return 147 - (u - 285) * .22 + fur;
            return Math.Min(150, 134 + (u - 343) * .9);             // under her chin, past the leg that was there
        }

        static double Smooth(double x) { x = Math.Max(0, Math.Min(1, x)); return x * x * (3 - 2 * x); }

        /// <summary>One leg, bent at its joints: the paw follows its path and the rest of the leg follows the paw.</summary>
        /// <param name="round">Where it is in its step, in whole rounds: the paw lands at 0 and leaves the ground at <see cref="Planted"/>.</param>
        /// <param name="sink">How much lower her body is than on the drawing.</param>
        /// <param name="on">How much further forward.</param>
        /// <param name="high">How far she is off the ground.</param>
        void DrawLeg(Part p, bool fore, double round, bool far, double sink, double on, bool run, double high)
        {
            double[] x0 = fore ? ForeX : HindX, y0 = fore ? ForeY : HindY, x = new double[5], y = new double[5];
            double at = round - Math.Floor(round), planted = run ? Bounding : Planted;
            double reach = WalkSpeed * Part.Density * planted * (run ? (double)Bounds / RunFps : (double)Strides / WalkFps) / 2;
            double air = Math.Max(0, (at - planted) / (1 - planted)), down = Math.Min(1, at / planted);
            // in the air a running leg stretches out further than it does on the ground
            double swing = at < planted ? reach * (1 - 2 * down) : -reach * Math.Cos(air * Math.PI) - (run ? 34 * Math.Sin(air * Math.PI * 2) : 0);
            double lift = Math.Sin(Math.PI * Math.Pow(air, .8)) * (run ? fore ? 24 : 28 : fore ? 14 : 13);
            lift += high * Smooth(air / .15) * Smooth((1 - air) / .15);

            // how far the last long bone leans forward over the paw, and how far the toes point down, in degrees
            double lean, point;
            if (fore)
            {
                lean = at < planted ? -14 + 24 * down + 26 * Smooth((down - .7) / .3) : 36 + 16 * Math.Sin(Math.PI * Math.Min(1, air * 1.15)) - 50 * Smooth(air);
                point = at < planted ? 38 * Smooth((down - .8) / .2) : 38 + 26 * Math.Sin(Math.PI * air) - 38 * Smooth(air);
            }
            else
            {
                lean = at < planted ? -8 + 16 * down + 30 * Smooth((down - .6) / .4) : 38 + 12 * Math.Sin(Math.PI * air) - 46 * Smooth(air);
                point = at < planted ? 36 * Smooth((down - .75) / .25) : 36 + 16 * Math.Sin(Math.PI * air) - 36 * Smooth(air);
            }

            // the shoulder blade and the pelvis swing along a little
            x[0] = x0[0] + on + swing * (fore ? .16 : .08); y[0] = y0[0] + sink;
            double foot = Bone(x0, y0, 3), toes = point * Math.PI / 180, over = lean * Math.PI / 180;
            double tipX = x0[0] + (fore ? 14 : 12) + swing, tipY = p.H - 6 - lift;        // the toes stay where they are as the heel comes up
            x[4] = tipX; y[4] = tipY;
            x[3] = tipX - foot * Math.Cos(toes); y[3] = tipY - foot * Math.Sin(toes) - 2 * Math.Cos(toes);
            double shin = Bone(x0, y0, 2);
            x[2] = x[3] + shin * Math.Sin(over); y[2] = y[3] - shin * Math.Cos(over);

            // two bones between the hip and the heel: the knee bends forward, the elbow back
            double a = Bone(x0, y0, 0), b = Bone(x0, y0, 1), dx = x[2] - x[0], dy = y[2] - y[0], d = Math.Sqrt(dx * dx + dy * dy);
            // no tighter or straighter than the drawing can follow
            double fit = d / (a + b), most = fit > .995 ? fit / .995 : fit < .9 ? fit / .9 : 1; a *= most; b *= most;
            double along = (a * a - b * b + d * d) / (2 * d), out_ = Math.Sqrt(Math.Max(0, a * a - along * along)) * (fore ? -1 : 1);
            x[1] = x[0] + (dx * along + dy * out_) / d; y[1] = y[0] + (dy * along - dx * out_) / d;

            double x1 = x.Min() - 50, x2 = x.Max() + 50;
            c.Sprite(p, p.W / 2.0, p.H, 26, Ground, 0, 1, 1, (ref double u, ref double v) =>
            {
                if (u < x1 || u > x2 || v < 60) { u = -99; return; }
                // Every bone says where on the drawing this point is. The nearest ones count most.
                double su = 0, sv = 0, all = 0, near = 1e9; int which = 0;
                for (int i = 0; i < 4; i++)
                {
                    double bx = x[i + 1] - x[i], by = y[i + 1] - y[i], len = Math.Sqrt(bx * bx + by * by), px = u - x[i], py = v - y[i];
                    double far1 = (px * bx + py * by) / len, side = (py * bx - px * by) / len, past = Math.Max(0, Math.Max(-far1, far1 - len));
                    double cx = x0[i + 1] - x0[i], cy = y0[i + 1] - y0[i], was = Math.Sqrt(cx * cx + cy * cy);
                    double off = past * past + side * side, w = 1 / (off + 6);
                    if (off < near) { near = off; which = i; } w *= w * w;
                    double go = far1 * was / len;
                    su += w * (x0[i] + (cx * go - cy * side) / was); sv += w * (y0[i] + (cy * go + cx * side) / was); all += w;
                }
                if (which > 0 && near > (which == 1 ? 900 : 484)) { u = -99; return; }       // too far from the leg to be on it
                u = su / all; v = sv / all;
            }, fore ? (Func<double, double, double>)ForeLeg : HindLeg, far ? .6f : 1);
        }

        static double Bone(double[] x, double[] y, int i) { double a = x[i + 1] - x[i], b = y[i + 1] - y[i]; return Math.Sqrt(a * a + b * b); }

        // Where the near legs are on the drawing. They fade into her body at the top.
        static double HindLeg(double u, double v)
        {
            if (u < 50 || u > 150 || Tail(u, v)) return 0;
            return Smooth((v - 62) / 44) * (v > 152 ? (u < 112 ? 1 : 0) : Smooth((146 - u) / 24));
        }
        static double ForeLeg(double u, double v)
        {
            if (u < 222 || u > (v > 130 && v < 192 ? 282 : 300)) return 0;
            return Smooth((v - 70) / 44) * (v > 150 ? (u > 231 && u < 289 ? 1 : 0) : Smooth((u - 222) / 12) * Smooth((296 - Math.Max(0, v - 125) * .3 - u) / 8));
        }

        /// <summary>Whether this point of the drawing is on her tail, and not on the leg beside it.</summary>
        static bool Tail(double u, double v) { return u < 72 - Math.Max(0, v - 108) * .5; }

        // She is drawn on the prowl, with her head low. On a walk she carries it high.
        const double HeadTurn = 14, HeadX = -12, HeadY = -37;
        /// <param name="ears">How far her ears lean back.</param>
        static void RaiseHead(ref double u, ref double v, double raise, double ears)
        {
            double much = Math.Max(0, Math.Min(1, (u - 225) / 95)); much = much * much * (3 - 2 * much);
            if (much <= 0) return;
            much *= raise;
            double a = HeadTurn * much * Math.PI / 180, x = u - 270, y = v - 100 + 14 * much;
            u = 270 + x * Math.Cos(a) - y * Math.Sin(a); v = 100 + x * Math.Sin(a) + y * Math.Cos(a);
            u += ears * Math.Max(0, 66 - v) * Smooth((u - 295) / 25);
        }

        /// <summary>The side view, for everything she does on the move.</summary>
        /// <param name="turn">Degrees clockwise: negative lifts her nose.</param>
        /// <param name="lift">How far the middle of the drawing is above the ground; 0 keeps her paws on it.</param>
        /// <param name="splay">Sheet pixels the front legs reach forward and the back legs reach back.</param>
        void DrawSide(Hat hat, double turn, double lift, double size, double splay, double phase = 0, double stride = 0)
        {
            var p = Sprites.Walking;
            double jx = p.W / 2.0, jy = lift > 0 ? p.H / 2.0 : p.H, x = 26, y = lift > 0 ? Ground - lift : Ground;
            c.Sprite(p, jx, jy, x, y, turn, size, 1, (ref double u, ref double v) =>
            {
                double low = Math.Max(0, Math.Min(1, (v - 138) / 74.0));        // 0 at the belly, 1 at the paws
                if (low <= 0) return;
                double step = u > 305 + low * 22 || u < 136 ? phase : phase + Math.PI;
                u -= (stride * Math.Sin(step) + splay * Math.Max(-1, Math.Min(1, (u - p.W / 2.0) / 90))) * low * low;
                if (splay == 0) v -= PawDrop(u, low) * low;        // in mid-air there is no line to meet
            });
            Wear(hat, p, jx, jy, x, y, turn, 368, 62, 12, size * .92);
        }

        /// <summary>Low on all fours, ready to jump, with a wiggle at the back when she is after something.</summary>
        /// <param name="up">How far above the ground she is.</param>
        void DrawLow(double t, Hat hat, double up = 0)
        {
            var p = Sprites.Loaf;
            double wiggle = Math.Sin(t * Math.PI * 4) * 6;
            c.Sprite(p, p.W / 2.0, p.H, 26, Ground - up, 0, 1, 1, (ref double u, ref double v) =>
                u -= wiggle * Math.Max(0, Math.Min(1, (u - 150) / 70)) * Math.Max(0, Math.Min(1, (p.H - v) / 60)));
            Wear(hat, p, p.W / 2.0, p.H, 26, Ground - up, 0, 97, 45, 0, 1);
        }

        /// <summary>Under her parachute she sits in her basket.</summary>
        void DrawFloating(double t, Hat hat)
        {
            const double x = W / 2.0, brim = -5, bottom = 46, size = .8;
            double swing = Math.Sin(t * 2) * 4, open = Math.Min(1, .3 + t * 2.5), a = swing * Math.PI / 180;
            // everything hangs from the middle of the canopy's edge
            Action<Part, double, double> hang = (p, up, big) => c.Sprite(p, p.W / 2.0, p.H - (bottom - up - brim) * Part.Density / big, x, brim, swing, big);
            Action<double, double, double> rope = (from, dx, down) => c.Line(x + from * 23 * open, brim - 1,
                x + dx * Math.Cos(a) - (down - brim) * Math.Sin(a), brim + dx * Math.Sin(a) + (down - brim) * Math.Cos(a), .2, 0xFF4A4348, .95);
            rope(-.4, -12, bottom - 9); rope(.4, 12, bottom - 9);
            hang(Sprites.BedBacks[Cushion], 2.8, size);
            var cat = Sprites.Loaf;
            hang(cat, 3.7, .88);
            Wear(hat, cat, cat.W / 2.0, cat.H - (bottom - 3.7 - brim) * Part.Density / .88, x, brim, swing, 97, 45, 0, .88);
            hang(Sprites.BedFronts[Cushion], 0, size);
            rope(-.95, -18, bottom - 6.6); rope(.95, 18, bottom - 6.6);
            DrawCanopy(x, brim, open);
        }

        /// <summary>The drawing has depth, the taskbar has none: how far each paw comes down to meet the same line.</summary>
        static double PawDrop(double u, double low) { return u > 305 + low * 22 ? 0 : u > 232 ? 5 : u > 136 ? 10 : 8; }

        // ---- her things ----

        static int yarn, cushion;
        /// <summary>The colour of her yarn: red, blue, green, or all of them.</summary>
        public static int Yarn { get { return yarn; } set { if (value != yarn) { yarn = value; drawn.Clear(); } } }
        /// <summary>The colour of the cushion in her bed: red, blue, green, purple or golden.</summary>
        public static int Cushion { get { return cushion; } set { if (value != cushion) { cushion = value; drawn.Clear(); } } }
        /// <summary>The last one to choose from: by season, and then every <see cref="Hat"/>.</summary>
        public const int LastChoice = (int)Hat.Cap + 1;
        /// <summary>For how far yarn has rolled: this many steps are once around. More than that is the next colour.</summary>
        public const int Around = 24;

        /// <summary>Where the middle of the laser dot is, in units below the top of her head room.</summary>
        public const int LaserY = CatH - 6;

        /// <summary>A picture of one of her things, as large as one of her, with the thing in the middle of the bottom edge.</summary>
        /// <param name="step">How far the yarn has rolled, or how often the treat has been bitten, or 1 for a mouse that heads left, or which find, cushion or hat it is.</param>
        public uint[] Render(Thing what, int step, double scale)
        {
            var key = ((Pose)(-1 - (int)what), step, false, Hat.None, scale, 0, Dress.None);
            if (drawn.TryGetValue(key, out var px)) return px;
            if (c == null || c.K != scale) c = new Canvas(scale); else c.Clear();
            const double x = W / 2.0;
            if (what == Thing.Yarn) DrawYarn(x, step % Around * Math.PI / 12, step / Around);
            else if (what == Thing.Bed) { DrawBed(false, step); DrawBed(true, step); }
            else if (what == Thing.Box) { DrawBox(false); DrawBox(true); }
            else if (what == Thing.Mouse) { c.Sprite(Sprites.Mouse, 48, 49, x, Ground, 0, 1.1); if (step == 1) c.Mirror(); }
            else if (what == Thing.Laser)
            {
                foreach (var (size, alpha) in new[] { (4.5, .12), (3.2, .2), (2.2, .45), (1.5, 1.0) }) c.Line(x, LaserY, x, LaserY, size, 0xFFFF2030, alpha);
                c.Line(x, LaserY, x, LaserY, .7, 0xFFFFD8D8);
            }
            else if (what == Thing.Crown) c.Sprite(Sprites.Crown, 50, 70, x, Ground, 0, 1);
            else if (what == Thing.Hat) { var p = (Hat)step == Hat.Cap ? Sprites.Cap : Sprites.Wreath; c.Sprite(p, p.W / 2.0, p.H, x, Ground); }
            else if (what == Thing.Gift) { var p = Sprites.Finds[step]; c.Sprite(p, p.W / 2.0, p.H - 2, x, Ground, 0, .95); }
            else c.Sprite(what == Thing.Fish ? Sprites.GoldenFish : Sprites.Biscuit, 32 + step * 6, 38, x, Ground, 0, .8 * (1 - step * .22));
            px = c.ToPixels();
            if ((drawn.Count + 1L) * px.Length > MostPixels) drawn.Clear();
            return drawn[key] = px;
        }

        /// <summary>The picture of what was thrown for her, or of what she found.</summary>
        /// <param name="pixels">What the yarn's place is measured in, for one cat unit.</param>
        public uint[] Render(Yarn toy, double scale, double pixels)
        {
            if (toy.Find >= 0) return Render(Thing.Gift, toy.Find, scale);
            if (toy.Food) return Render(toy.Golden ? Thing.Fish : Thing.Treat, toy.Bites, scale);
            return toy.Runs ? Render(Thing.Mouse, toy.FaceLeft ? 1 : 0, scale) : Render(Thing.Yarn, ((int)(toy.X / pixels / 1.5) % Around + Around) % Around + Yarn * Around, scale);
        }

        /// <summary>The bed in two halves, so that she can lie between them.</summary>
        void DrawBed(bool front, int cushion)
        {
            if (front) c.Sprite(Sprites.BedFronts[cushion], 196, 76, W / 2.0, Ground);
            else c.Sprite(Sprites.BedBacks[cushion], 196, 84, W / 2.0, Ground - 3.5);
        }

        /// <summary>The cardboard box, in two halves as well.</summary>
        void DrawBox(bool front)
        {
            if (front) c.Sprite(Sprites.BoxFront, 170, 103, W / 2.0, Ground);
            else c.Sprite(Sprites.BoxBack, 170, 96, W / 2.0, Ground - 5);
        }

        static readonly uint[] dark = { 0xFF7E2430, 0xFF24457E, 0xFF2C6238, 0xFF8A6418, 0xFF5A347E }, bright = { 0xFFE0605C, 0xFF6CA4E4, 0xFF7CC47C, 0xFFF4CC58, 0xFFB08AE0 };

        /// <param name="colour">The one after the green one has all of them.</param>
        void DrawYarn(double x, double turn, int colour)
        {
            const double r = 5.6;
            double y = Ground - r;
            c.Paint(x - r, y - r, x + r, y + r, (px, py) =>
            {
                double dx = px - x, dy = py - y, far = Math.Sqrt(dx * dx + dy * dy) / r;
                if (far > 1) return 0;
                double u = dx * Math.Cos(turn) + dy * Math.Sin(turn), v = dy * Math.Cos(turn) - dx * Math.Sin(turn);
                bool other = u * .6 + v * .8 > 1.2;                                 // two windings, one across the other
                double strand = Math.Abs(Math.Sin((other ? u * .9 - v * .5 : v + u * u * .06) * 2.6));
                double light = 1 - .3 * far * far + .22 * (-dx - dy) / (2 * r);
                int dye = colour < 3 ? colour : new[] { 0, 3, 2, 1, 4 }[Math.Max(0, Math.Min(4, (int)((v / r + 1) * 2.5)))];
                uint wool = Canvas.Mix(dark[dye], bright[dye], strand * .75 + .15);
                return Canvas.Mix(Canvas.Mix(0xFF000000, dark[dye], .45), wool, Math.Min(1, light) * (far > .92 ? .55 : 1));
            });
        }

        // ---- hats ----

        /// <summary>Puts a hat on the head point (headX, headY) of a drawing that hangs from its joint at (x, y).</summary>
        void Wear(Hat hat, Part p, double jointX, double jointY, double x, double y, double turn, double headX, double headY, double tilt, double size, double raised = 0, double neckX = 0, double neckY = 0)
        {
            if (scarf) Wrap(p, jointX, jointY, x, y, turn, size, raised, neckX, neckY);
            if (hat == Hat.None) return;
            Place(jointX, jointY, x, y, turn, headX, headY, size, out double hx, out double hy);
            if (hat == Hat.Winter) c.Sprite(Sprites.Santa, 103, 57, hx, hy, turn + tilt, size * 1.06);
            else if (hat == Hat.Summer) c.Sprite(Sprites.Straw, 75, 70, hx, hy, turn + tilt - 4, size * .92);
            else if (hat == Hat.Witch) c.Sprite(Sprites.Witch, 75, 106, hx, hy, turn + tilt - 4, size * .92);
            else if (hat == Hat.Party) c.Sprite(Sprites.Party, 48, 117, hx, hy, turn + tilt + 6, size * .62);
            else if (hat == Hat.Bow) c.Sprite(Sprites.Bow, 52, 44, hx, hy, turn + tilt, size * .72);
            else if (hat == Hat.Crown) c.Sprite(Sprites.Crown, 50, 66, hx, hy, turn + tilt, size * .8);
            else if (hat == Hat.Wreath) c.Sprite(Sprites.Wreath, 62, 40, hx, hy, turn + tilt, size * .8);
            else if (hat == Hat.Cap) c.Sprite(Sprites.Cap, 75, 72, hx, hy, turn + tilt - 3, size * .82);
            else c.Sprite(Sprites.Pumpkin, 60, 78, hx, hy, turn + tilt - 3, size * .8);
        }

        /// <summary>Where a point on a drawing ends up, when it hangs from its joint at (x, y).</summary>
        static void Place(double jointX, double jointY, double x, double y, double turn, double u, double v, double size, out double px, out double py)
        {
            double a = turn * Math.PI / 180, dx = (u - jointX) * size / Part.Density, dy = (v - jointY) * size / Part.Density;
            px = x + dx * Math.Cos(a) - dy * Math.Sin(a); py = y + dx * Math.Sin(a) + dy * Math.Cos(a);
        }

        /// <summary>Puts the scarf around her neck, in the drawings that show one.</summary>
        void Wrap(Part p, double jointX, double jointY, double x, double y, double turn, double size, double raised, double neckX, double neckY)
        {
            double u, v, tilt, big;
            if (p == Sprites.Sitting) { u = 163; v = 138; tilt = 0; big = .92; }
            else if (p == Sprites.Petted) { u = 138; v = 122; tilt = -4; big = .92; }
            else if (p == Sprites.Loaf) { u = 95; v = 150; tilt = 0; big = 1; }
            else if (raised > 0) { u = 319 + neckX; v = 100 - 24 * raised + neckY; tilt = -52 - HeadTurn * raised; big = .78; }
            else if (p == Sprites.Walking) { u = 318; v = 100; tilt = -52; big = .78; }
            else return;                            // tucked in
            Place(jointX, jointY, x, y, turn, u, v, size, out double nx, out double ny);
            c.Sprite(Sprites.Scarf, 70, 36, nx, ny, turn + tilt, size * big);
        }

        // ---- umbrella ----

        /// <summary>Where it stands: the foot of its pole, and the middle of its edge.</summary>
        sealed class Stand { public double FootX, FootY, X, Brim; }

        /// <returns>Null where there is no room for one, or she is indoors in her box or bed.</returns>
        static Stand Shelter(Pose pose)
        {
            switch (pose)
            {
                case Pose.Sit: case Pose.Groom: case Pose.Happy: case Pose.Meow: case Pose.Eat: case Pose.Yawn: case Pose.Stretch: case Pose.Pant: case Pose.Type:
                    return new Stand { FootX = 9, FootY = Ground - .6, X = 26, Brim = -3 };
                case Pose.Walk: case Pose.Run: return new Stand { FootX = 24, FootY = 30, X = 28, Brim = 12 };
                case Pose.Sleep: return new Stand { FootX = 7, FootY = Ground - .6, X = 26, Brim = 13 };
                default: return null;
            }
        }

        void DrawPole(Stand s) { c.Line(s.FootX, s.FootY, s.X, s.Brim - 10, .75, 0xFF3A2A26); c.Line(s.FootX, s.FootY, s.X, s.Brim - 10, .4, 0xFF9A7350); }

        void DrawUmbrella(Stand s)
        {
            const double rx = 24, ry = 14;
            c.Line(s.X, s.Brim - ry - 2, s.X, s.Brim - ry + 1, .7, 0xFF3A2A26);
            c.Paint(s.X - rx, s.Brim - ry, s.X + rx, s.Brim, (x, y) =>
            {
                double u = (x - s.X) / rx, v = (y - s.Brim) / ry;
                if (u * u + v * v > 1 || y > s.Brim - 2 * Math.Abs(Math.Cos(u * Math.PI * 2.5))) return 0;
                double half = Math.Sqrt(Math.Max(.0001, 1 - v * v)), across = (u / half + 1) * 2.5, fold = across - Math.Floor(across);
                double shade = .05 + .25 * Math.Max(0, u) + .2 * (1 + v) + .45 * Math.Pow(Math.Abs(fold - .5) * 2, 6);
                return Canvas.Mix((int)Math.Floor(across) % 2 == 0 ? 0xFF3F7FA8 : 0xFF5B9CC2, 0xFF1C2E44, shade * .8);
            });
        }

        // ---- extras ----

        void DrawCanopy(double cx, double brim, double open)        // it unfolds as it catches the air
        {
            double rx = 23 * open, ry = 21 * open;
            c.Paint(cx - rx, brim - ry, cx + rx, brim, (x, y) =>
            {
                double u = (x - cx) / rx, v = (y - brim) / ry;
                if (u * u + v * v > 1 || y > brim - 2.2 * Math.Abs(Math.Cos(u * Math.PI * 2.5))) return 0;
                double half = Math.Sqrt(Math.Max(.0001, 1 - v * v)), across = (u / half + 1) * 2.5, fold = across - Math.Floor(across);
                uint cloth = (int)Math.Floor(across) % 2 == 0 ? 0xFFC5403C : 0xFFF4EBE0;
                double shade = .1 + .3 * Math.Max(0, u) + .22 * (1 + v) + .3 * Math.Pow(Math.Abs(fold - .5) * 2, 4);
                return Canvas.Mix(cloth, 0xFF4A2A34, shade * .75);
            });
        }

        void DrawZs(double t, bool faceLeft)
        {
            for (int i = 0; i < 2; i++)
            {
                double u = (t * 3 / 7 + i * 0.5) % 1, s = 2.6 + u * 1.8, x = (faceLeft ? 5 : 42) + u * 4, y = 13 - u * 17;
                double fade = Math.Min(1, Math.Min(u * 6, (1 - u) * 4));
                for (int pass = 0; pass < 2; pass++)            // dark edge keeps it readable on any wallpaper
                {
                    uint ink = pass == 0 ? 0xFF3C4568 : White;
                    double w = pass == 0 ? .85 : .38;
                    c.Line(x, y, x + s, y, w, ink, fade); c.Line(x + s, y, x, y + s, w, ink, fade); c.Line(x, y + s, x + s, y + s, w, ink, fade);
                }
            }
        }

        void DrawMeow(bool faceLeft, Hat hat)
        {
            double y = hat == Hat.None ? 6.5 : -1.5;            // the tail ends just above her head
            if (faceLeft) c.Sprite(Sprites.MeowLeft, 212, 127, 25.5, y); else c.Sprite(Sprites.MeowRight, 14, 127, 26.5, y);
        }

        void DrawHearts(double t)
        {
            for (int i = 0; i < 3; i++)
            {
                double u = (t / 1.5 + i / 3.0) % 1, x = 6 + i * 20 + Math.Sin(u * 6 + i) * 1.5, y = 16 - u * 20, s = 2.4 * Math.Min(1, u * 5);
                if (s < .2) continue;
                c.Paint(x - s * 1.3, y - s * 1.3, x + s * 1.3, y + s * 1.3, (px, py) =>
                {
                    double a = (px - x) / s, b = (y - py) / s + .1, q = a * a + b * b - .75;
                    return q * q * q - a * a * b * b * b * 1.4 <= 0 ? Canvas.Mix(White, Heart, .45 + Math.Sqrt((a + .4) * (a + .4) + (b - .5) * (b - .5))) : 0;
                });
            }
        }
    }
}
