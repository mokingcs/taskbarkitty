using System;

namespace TaskbarKitty
{
    public enum Pose { Sit, Walk, Sleep, Groom, Happy, Held, Fall, Parachute }

    public sealed class Coat
    {
        public readonly string Name;
        public readonly uint Fur, Marks, Belly, Eyes, Nose;
        public readonly bool Stripes, Patches, Socks, Real;

        Coat(string name, uint fur, uint marks, uint belly, uint eyes, uint nose,
             bool stripes = false, bool patches = false, bool socks = false, bool real = false)
        {
            Name = name; Fur = fur; Marks = marks; Belly = belly; Eyes = eyes; Nose = nose;
            Stripes = stripes; Patches = patches; Socks = socks; Real = real;
        }

        // Settings remember the position in this list, so new coats go at the end.
        public static readonly Coat[] All =
        {
            new Coat("Orange tabby", 0xFFE39B52, 0xFFAF5F26, 0xFFF9E6C8, 0xFFB9A93C, 0xFFD98A7C, stripes: true),
            new Coat("Grey tabby",   0xFFA0A3A8, 0xFF50545C, 0xFFE4E4E3, 0xFF9DB35A, 0xFFC08A84, stripes: true),
            new Coat("Tuxedo",       0xFF3A3A42, 0xFF2A2A31, 0xFFF6F5F2, 0xFFC5C552, 0xFFC98F8B, socks: true),
            new Coat("Calico",       0xFFF7F1E8, 0xFFD98A3E, 0xFFFCFAF6, 0xFFB5A548, 0xFFE09C94, patches: true),
            new Coat("White",        0xFFF4F2EE, 0xFFF4F2EE, 0xFFFFFFFF, 0xFF6FA8D6, 0xFFE6A39C),
            new Coat("Real tabby",   0xFFA39689, 0xFF433A35, 0xFFEBD9C5, 0xFF9AA25C, 0xFFA8695A, real: true),
        };
    }

    /// <summary>Draws the cat into a pixel buffer. No Windows code here, so it can be previewed anywhere.</summary>
    public sealed class CatArt
    {
        /// <summary>The cat fits in W x CatH units. Sky is the room above her for the parachute, at negative y.</summary>
        public const int W = 52, CatH = 48, Sky = 28, H = CatH + Sky;
        const double Ground = CatH;                 // the taskbar's top edge
        const uint White = 0xFFFFFFFF, Red = 0xFFC9303F, Heart = 0xFFF0506E, Dark = 0xFF1B1719, Black = 0xFF3B3335;

        Canvas c;
        Coat coat = Coat.All[0];

        /// <param name="t">Seconds spent in this pose.</param>
        /// <param name="lookX">Where the eyes point, -1 to 1, in screen direction.</param>
        /// <param name="scale">Screen pixels per unit.</param>
        /// <returns>ARGB pixels, W * scale wide and H * scale high.</returns>
        public uint[] Render(Pose pose, double t, bool faceLeft, int lookX, int lookY, Coat wear, bool santaHat, int scale)
        {
            coat = wear;
            int k = scale == 1 ? 3 : scale == 2 ? 4 : scale;       // draw small cats bigger first, to keep the fur fine
            if (c == null || c.K != k) c = new Canvas(k); else c.Clear();
            if (faceLeft) lookX = -lookX;

            if (pose == Pose.Parachute) DrawCanopy(t);
            c.Gloss = coat.Real ? .24 : .13;
            double hatX, hatY;
            switch (pose)
            {
                case Pose.Walk: DrawWalk(t, out hatX, out hatY); break;
                case Pose.Sleep: DrawSleep(t, out hatX, out hatY); break;
                case Pose.Held: DrawHeld(t, false, out hatX, out hatY); break;
                case Pose.Fall: DrawHeld(t * 2, false, out hatX, out hatY); break;
                case Pose.Parachute: DrawHeld(t * .6, true, out hatX, out hatY); break;
                default: DrawSit(pose, t, lookX, lookY, out hatX, out hatY); break;
            }
            if (santaHat) SantaHat(hatX, hatY);

            if (faceLeft) c.Mirror();
            if (pose == Pose.Sleep) DrawZs(t, faceLeft);
            if (pose == Pose.Happy) DrawHearts(t);
            return c.ToPixels(scale);
        }

        // ---- poses ----

        void DrawSit(Pose pose, double t, int lookX, int lookY, out double hatX, out double hatY)
        {
            bool happy = pose == Pose.Happy, groom = pose == Pose.Groom;
            double s = Math.Sin(t * (happy ? 5 : 1.7)), breath = Math.Sin(t * 2.2) * .12;
            Tail(17, 45.6, 7, 48.5, 3 + s, 41, 6.5 + s * 2, 31.5);

            if (coat.Real) { DrawRealSit(happy, groom, t, s, breath, lookX, lookY, out hatX, out hatY); return; }

            // back and haunch, then chest, then the front legs
            c.Fur(new[] { new Bone(27, 27, 6, 22.5, 37, 8 + breath), new Bone(22.5, 37, 8, 21.5, 40.6, 7.4) }, Body(80, 0), 80, 3);
            c.Fur(new[] { new Bone(18.5, 41.5, 5.6, 20, 43, 5) }, Body(50, 0), 65);
            Paw(21.5, 46.3, 3.2);
            c.Fur(new[] { new Bone(28.5, 25, 5, 28.5, 34, 5.6 + breath), new Bone(28.5, 34, 5.6, 28, 39, 4) }, Chest(28.8, 32, 4.6, 9), 88, 2);
            Leg(25.8, 34, 25.4, 45);
            if (!groom) Leg(31.2, 34, 31.4, 45);

            double hx = 28.5, hy = 17.5;
            if (groom)
            {
                double lick = Math.Sin(t * 7);
                hx += .6; hy += 1.6 + lick * .5;
                Head(hx, hy, Look.Closed, 0, 1, 7);
                c.Fur(new[] { new Bone(32.4, 35, 2.5, 36.2, 31.5, 2), new Bone(36.2, 31.5, 2, 32.6, 24.8 + lick * .5, 1.8) }, LegColour(30, 26), 90, 1);
                Paw(32.2, 24.4 + lick * .5, 2);
                c.Oval(30.2, 23.6 + lick * .5, .9, .6, 0xFFE58A93);
            }
            else
            {
                double nod = happy ? Math.Sin(t * 5) : 0;
                hx += lookX * .5 + nod * .3; hy += lookY * .4;
                Head(hx, hy, happy ? Look.Happy : t % 3.7 > 3.55 ? Look.Closed : Look.Open, lookX, lookY, nod * 3);
            }
            hatX = hx; hatY = hy - 5.9;
        }

        /// <summary>Broad chest, heavy haunch, sturdy legs close together: proportions measured from a real cat.</summary>
        void DrawRealSit(bool happy, bool groom, double t, double s, double breath, int lookX, int lookY, out double hatX, out double hatY)
        {
            c.Fur(new[] { new Bone(28.5, 22, 5.2, 20.5, 36, 8 + breath), new Bone(20.5, 36, 8 + breath, 19.6, 39.6, 7.9) }, Body(65, 0), 62, 4);
            c.Fur(new[] { new Bone(18.2, 39.8, 6, 19, 42.2, 5.6) }, Body(30, 1), 50, 2);
            Paw(22, 46.3, 3);
            c.Fur(new[] { new Bone(30, 20, 5.2, 29.2, 28, 6.5 + breath), new Bone(29.2, 28, 6.5 + breath, 28.7, 35, 5.4), new Bone(28.7, 35, 5.4, 28.4, 40, 3.2) }, Chest(29, 33, 3.6, 11), 88, 4, .45);
            Leg(25.2, 32, 25.9, 45.2);
            if (!groom) Leg(32.4, 32, 31.2, 45.2);

            double hx = 30, hy = 15.6;
            if (groom)
            {
                double lick = Math.Sin(t * 7);
                hy += 1.8 + lick * .5;
                Head(hx, hy, Look.Closed, 0, 1, 6);
                c.Fur(new[] { new Bone(33.4, 34, 3, 37.4, 30.5, 2.3), new Bone(37.4, 30.5, 2.3, 34, 24.2 + lick * .5, 1.9) }, LegColour(29, 24), 90, 1);
                Paw(33.6, 23.6 + lick * .5, 2.2);
                c.Oval(31.4, 22.9 + lick * .5, .8, .5, 0xFFD9838A);
            }
            else
            {
                double nod = happy ? Math.Sin(t * 5) : 0;
                hx += lookX * .5 + nod * .3; hy += lookY * .4;
                Head(hx, hy, happy ? Look.Happy : t % 4.7 > 4.55 ? Look.Closed : Look.Open, lookX, lookY, nod * 3);
            }
            hatX = hx; hatY = hy - 5.4;
        }

        void DrawWalk(double t, out double hatX, out double hatY)
        {
            double p = t * 7.5, bob = Math.Sin(p * 2) * .3, y = 30.5 + bob, sway = Math.Sin(t * 3.5);
            Tail(9.5, y - 2, 2, y - 1, 1.8 + sway * .5, y - 10, 5 + sway * 1.4, y - 17);
            Stride(15, 36, p + Math.PI, true, true); Stride(33, 35, p + Math.PI * .5, false, true);
            var colour = Body(0, 5.2);
            c.Fur(new[] { new Bone(13.5, y + .3, 6.4, 23, y + .9, 5.7), new Bone(23, y + .9, 5.7, 32, y + .2, 6.2), new Bone(32, y - .6, 5.4, 37.5, y - 6, 4.5) },
                  (x, yy) => Canvas.Mix(colour(x, yy), coat.Belly, coat.Socks ? Math.Min((x - 33) / 2, (yy - y) / 2) : (yy - y - (coat.Real ? 2.5 : 4)) / 5), 8, 3);
            c.Fur(new[] { new Bone(13.2, y + 1.5, 5, 13, y + 5, 3.6) }, colour, 75, 1.5);
            Stride(12, 36, p, true, false); Stride(31, 35, p - Math.PI * .5, false, false);
            double hx = 39, hy = y - 9.4 + Math.Sin(p * 2 + 1) * .2;
            Head(hx, hy, t % 3.1 > 2.95 ? Look.Closed : Look.Open, 1, 0, Math.Sin(p) * 1.5);
            hatX = hx; hatY = hy - 5.9;
        }

        void DrawSleep(double t, out double hatX, out double hatY)
        {
            double b = Math.Sin(t * 1.8) * .35;
            var colour = Body(10, 0);
            c.Fur(new[] { new Bone(14.5, 40.2 - b, 7.6 + b, 25, 39.6 - b, 8 + b), new Bone(25, 39.6 - b, 8 + b, 33, 42, 5.8) }, colour, 12, 3);
            c.Fur(new[] { new Bone(13.5, 42.6, 5.2, 18.5, 43.6, 4.2) }, colour, 40);
            Paw(24, 46.4, 2.2);
            Tail(8.5, 44, 6, 48.5, 18, 46.6, 26, 46.4);
            Paw(33.5, 46.3, 2.4); Paw(41, 46.3, 2.4);
            double hx = 37, hy = 38.8 - b * .3;
            Head(hx, hy, Look.Closed, 0, 0, 5);
            hatX = hx + .5; hatY = hy - 5.8;
        }

        void DrawHeld(double t, bool floating, out double hatX, out double hatY)
        {
            double s = Math.Sin(t * 5) * 1.2;
            Tail(26, 37, 24 - s, 45, 17 - s * 2, 47, 13 - s * 2, 41);
            Limb(23, 36, 21.5 + s, 45.4, 2.8); Limb(30, 36, 31.5 + s, 45.4, 2.8);
            c.Fur(new[] { new Bone(26.5, 25, 4.8, 26.5, 31, 5.4), new Bone(26.5, 31, 5.4, 26.5 + s * .2, 36, 5.8) }, Chest(26.5, 32, 3.8, 9), 90, 3);
            if (floating) { Limb(22.5, 28, 15.8 - s * .4, 20.5, 2.2); Limb(30.5, 28, 37.2 - s * .4, 20.5, 2.2); }   // paws up, holding the strings
            else { Limb(22.4, 27, 20 - s * .6, 35.5, 2.2); Limb(30.6, 27, 33 - s * .6, 35.5, 2.2); }
            Head(26.5, 17.5, floating ? t % 2 > 1.85 ? Look.Closed : Look.Open : Look.Wide, 0, floating ? 1 : 0, s);
            hatX = 26.5; hatY = 11.6;
        }

        // ---- the coat ----

        /// <summary>Colour of the body. Tabby bands run down across <paramref name="axis"/>, the direction of the spine.</summary>
        Func<double, double, uint> Body(double axis, double shift)
        {
            double ca = Math.Cos(axis * Math.PI / 180), sa = Math.Sin(axis * Math.PI / 180);
            Coat k = coat;
            return (x, y) =>
            {
                if (k.Patches) return Patch(x + shift, y);
                if (k.Real) return Ticked(x, y, (x * ca + y * sa + shift) * 1.35, .95);
                if (!k.Stripes) return k.Fur;
                double along = x * ca + y * sa + shift, wave = Canvas.Noise(x * .28, y * .28) * 1.5 + Canvas.Noise(x * .9, y * .9) * .35;
                double band = Math.Sin(along * 1.75 + wave) * 1.3 + Canvas.Noise(x * .5 + 9, y * .5) * .9 - .35;
                return Canvas.Mix(k.Fur, k.Marks, Math.Max(0, Math.Min(.8, band)));
            };
        }

        /// <summary>Real tabby fur: every hair is banded, so the stripes are soft, broken and never quite one colour.</summary>
        uint Ticked(double x, double y, double stripe, double strength)
        {
            double wave = Canvas.Noise(x * .22, y * .22) * 1.6 + Canvas.Noise(x * .7, y * .7) * .5, broken = .65 + .45 * Canvas.Noise(x * .35 + 5, y * .3 + 9);
            double band = Math.Max(0, Math.Sin(stripe + wave) * 1.15 - .1) * broken * strength;
            uint warm = Canvas.Mix(coat.Fur, 0xFFB89D83, .25 + .5 * Canvas.Noise(x * .16 + 30, y * .16));
            double hair = Canvas.Noise(x * 3.1, y * 2.3);
            return Canvas.Mix(Canvas.Mix(warm, coat.Marks, band + Math.Max(0, hair) * .18), coat.Belly, Math.Max(0, -hair) * .22);
        }

        uint Patch(double x, double y)
        {
            double a = Canvas.Noise(x * .13 + 3.3, y * .13 + 7.7) + Canvas.Noise(x * .7, y * .7) * .1, b = Canvas.Noise(x * .15 + 20.5, y * .15 + 2.2) + Canvas.Noise(x * .7, y * .7) * .1;
            return Canvas.Mix(Canvas.Mix(coat.Fur, coat.Marks, (a - .08) * 9), Black, (b - .2) * 9);
        }

        /// <summary>The body from the front, paler down the middle.</summary>
        Func<double, double, uint> Chest(double cx, double cy, double rx, double ry)
        {
            var body = Body(80, 0);
            Coat k = coat;
            return (x, y) =>
            {
                double dx = (x - cx) / rx, dy = (y - cy) / ry, d = 1 - Math.Sqrt(dx * dx + dy * dy) + Canvas.Noise(x * 1.2, y * .6) * .12;
                if (k.Real)
                {
                    // two dark necklaces sag across the chest
                    double sag = y - 24.5 + (x - cx) * (x - cx) * .07, lace = Math.Max(0, 1 - Math.Abs(sag) / 1.1) + .8 * Math.Max(0, 1 - Math.Abs(sag - 4.4) / .9);
                    return Canvas.Mix(Canvas.Mix(Ticked(x, y, y * 1.5, .3), k.Belly, d * 2), k.Marks, lace * (.72 + .25 * Canvas.Noise(x * .8, y)));
                }
                return Canvas.Mix(body(x, y), k.Belly, d * (k.Socks ? 9 : 2.2));
            };
        }

        /// <summary>Rings around the leg, and a pale paw between the two heights.</summary>
        Func<double, double, uint> LegColour(double top, double paw)
        {
            Coat k = coat;
            return (x, y) =>
            {
                double u = (y - top) / (paw - top);         // 0 at the shoulder, 1 at the paw
                if (k.Real) return Canvas.Mix(Ticked(x, y, y * 1.9, 1 - Math.Max(0, u) * .45), k.Belly, .12 + u * .5);
                uint fur = k.Patches ? Patch(x, Math.Min(y, 38)) : k.Fur;
                if (k.Stripes) fur = Canvas.Mix(fur, k.Marks, Math.Min(.65, Math.Sin(y * 2.3 + Canvas.Noise(x * .8, y * .5)) * 1.1 - .3));
                return Canvas.Mix(fur, k.Belly, k.Socks ? (u - .55) * 9 : u * 1.3 - .45);
            };
        }

        void Leg(double x0, double y0, double x1, double y1)
        {
            c.Fur(new[] { new Bone(x0, y0, coat.Real ? 3.2 : 2.9, x1, y1 - 1, coat.Real ? 2.25 : 2) }, LegColour(y0, y1), 90, 1, .25);
            Paw(x1 + (coat.Real ? 0 : .3), y1 + 1.2, 2.5);
        }

        void Limb(double x0, double y0, double x1, double y1, double r)
        {
            c.Fur(new[] { new Bone(x0, y0, r, x1, y1, r * .82) }, LegColour(y0, y1), 90, 1, .25);
            c.Fur(new[] { Bone.Ball(x1, y1 + (y1 > y0 ? .3 : -.3), r) }, (x, y) => PawFur, 90, 1, .2);
            for (int i = -1; i <= 1; i++) c.Oval(x1 + i * .95, y1 + (y1 > y0 ? .5 : -1.2) + (i == 0 ? -.3 : 0), .38, .45, 0xFFD98F8C, .9);
            c.Oval(x1, y1 + (y1 > y0 ? 1.5 : 0), .85, .6, 0xFFD98F8C, .9);
        }

        uint PawFur { get { return coat.Patches ? coat.Fur : Canvas.Mix(coat.Fur, coat.Belly, coat.Socks ? 1 : coat.Real ? .55 : .8); } }

        void Paw(double x, double y, double r)
        {
            uint fur = PawFur;
            c.Fur(new[] { new Bone(x - r * .3, y, 1.75, x + r * .35, y + .1, 1.65) }, (a, b) => fur, 0, 1, .15);
            for (int i = -1; i <= 1; i += 2) c.Hair(x + i * .75, y + .4, x + i * .8, y + 1.5, .16, Dark, .55, 0, true);
        }

        /// <summary>A walking leg: slides back on the ground, lifts and swings forward in the air.</summary>
        void Stride(double x, double top, double phase, bool hind, bool far)
        {
            double foot = x + Math.Sin(phase) * 4, lift = Math.Max(0, Math.Cos(phase)) * 1.7, y = Ground - 1.7 - lift;
            double kneeX = (x + foot) / 2 + (hind ? -1.6 : .5) + lift * .6, kneeY = (top + y) / 2 + .4;
            var colour = LegColour(top, y);
            uint shade = coat.Real ? 0xFF40362F : coat.Fur == 0xFF3A3A42 ? 0xFF222227 : 0xFF5A5050;
            Func<double, double, uint> tone = colour;
            if (far) tone = (a, b) => Canvas.Mix(colour(a, b), shade, coat.Real ? .4 : .3);
            c.Fur(new[] { new Bone(x, top, 3, kneeX, kneeY, 2.1), new Bone(kneeX, kneeY, 2.1, foot - .3, y - .3, 1.55) }, tone, 90, 1, .25);
            uint paw = far ? Canvas.Mix(PawFur, shade, .3) : PawFur;
            c.Fur(new[] { new Bone(foot - .2, y, 1.6, foot + 1.2, y + .2, 1.45) }, (a, b) => paw, 0, 1, .15);
        }

        void Tail(double x0, double y0, double x1, double y1, double x2, double y2, double x3, double y3)
        {
            const int n = 12;
            var at = new[] { x0, y0, x1, y1, x2, y2, x3, y3 };
            var bones = new Bone[n];
            var px = new double[n + 1]; var py = new double[n + 1];
            for (int i = 0; i <= n; i++) Canvas.Curve(at, i / (double)n, out px[i], out py[i]);
            for (int i = 0; i < n; i++) bones[i] = new Bone(px[i], py[i], 1.75 - .35 * i / n, px[i + 1], py[i + 1], 1.75 - .35 * (i + 1) / n);
            Coat k = coat;
            c.Fur(bones, (x, y) =>
            {
                double best = 1e9; int near = 0;
                for (int i = 0; i <= n; i++) { double d = (x - px[i]) * (x - px[i]) + (y - py[i]) * (y - py[i]); if (d < best) { best = d; near = i; } }
                double u = near / (double)n;
                if (k.Patches) return Canvas.Mix(k.Marks, Black, (u - .55) * 6);
                if (k.Socks) return Canvas.Mix(k.Fur, k.Belly, (u - .85) * 9);
                if (k.Real) return Canvas.Mix(Ticked(x, y, 0, 0), k.Marks, u > .86 ? .95 : near % 2 == 1 ? .4 + u * .5 : .08);
                if (!k.Stripes) return k.Fur;
                return Canvas.Mix(k.Fur, k.Marks, u > .86 ? .9 : near % 3 == 2 ? .75 : .1);
            }, 90, 1, .5);
        }

        // ---- the head ----

        enum Look { Open, Closed, Happy, Wide }

        void Head(double cx, double cy, Look eyes, double lookX, double lookY, double turn)
        {
            double ca = Math.Cos(turn * Math.PI / 180), sa = Math.Sin(turn * Math.PI / 180);
            Func<double, double, double> X = (x, y) => cx + x * ca - y * sa, Y = (x, y) => cy + x * sa + y * ca;
            Coat k = coat;
            if (k.Real) { RealHead(X, Y, cx, cy, ca, sa, eyes, lookX, lookY, turn); return; }

            for (int side = -1; side <= 1; side += 2)
            {
                uint ear = k.Patches ? side < 0 ? k.Marks : Black : k.Stripes ? Canvas.Mix(k.Fur, k.Marks, .35) : k.Fur;
                c.Fur(new[] { new Bone(X(side * 4.3, -3.6), Y(side * 4.3, -3.6), 2.9, X(side * 6.3, -10.2), Y(side * 6.3, -10.2), .45) }, (x, y) => ear, 90, 1, .2);
                c.Fur(new[] { new Bone(X(side * 4.5, -4.2), Y(side * 4.5, -4.2), 1.75, X(side * 6, -8.8), Y(side * 6, -8.8), .3) },
                      (x, y) => Canvas.Mix(0xFFDFA79C, k.Fur, .15), 90, 1, .1);
                for (int i = 0; i < 3; i++)                 // tufts inside the ear
                    c.Hair(X(side * (2.7 + i * .6), -4), Y(side * (2.7 + i * .6), -4), X(side * (4.2 + i * .6), -7.4 + i * .5), Y(side * (4.2 + i * .6), -7.4 + i * .5), .16, k.Belly, .8, 0, true);
            }

            Func<double, double, uint> face = (x, y) =>
            {
                double dx = x - cx, dy = y - cy, u = dx * ca + dy * sa, v = dy * ca - dx * sa, au = Math.Abs(u);
                double fuzz = Canvas.Noise(u * 1.4, v * 1.4) * .25;
                uint fur = k.Fur;
                if (k.Patches)
                {
                    fur = Canvas.Mix(fur, k.Marks, (-u - 1.6 + fuzz * 2) * 3 * Math.Max(0, Math.Min(1, 1.4 - v)));
                    fur = Canvas.Mix(fur, Black, (u - 2 + fuzz * 2) * 3 * Math.Max(0, Math.Min(1, .4 - v)));
                }
                if (k.Stripes)
                {
                    double brow = v < -2.2 ? Math.Cos(u * 2.6 + fuzz) * 1.6 - .6 : 0;                                  // the tabby M
                    double cheek = au > 4 && v > -1 ? Math.Sin(v * 2.4 - au * .9 + fuzz) * 1.6 - .5 : 0;
                    fur = Canvas.Mix(fur, k.Marks, Math.Min(.75, Math.Max(brow, cheek)));
                }
                double muzzle = 1 - Math.Sqrt(u * u / 13 + (v - 4.2) * (v - 4.2) / 7) + fuzz * .5;
                double blaze = k.Socks ? 1 - au / (.5 + Math.Max(0, v + 3) * .28) : 0;
                double round = k.Stripes ? 1 - Math.Sqrt((au - 2.9) * (au - 2.9) / 4.6 + (v - .2) * (v - .2) / 3.6) : 0;        // pale rings round the eyes
                return Canvas.Mix(Canvas.Mix(fur, k.Belly, Math.Min(.75, round * 1.4)), k.Belly, Math.Max(muzzle, v > -3 ? blaze : 0) * 3);
            };
            c.Fur(new[]
            {
                new Bone(X(-1.8, -.8), Y(-1.8, -.8), 5.6, X(1.8, -.8), Y(1.8, -.8), 5.6),
                new Bone(X(-3, 1.8), Y(-3, 1.8), 4.3, X(3, 1.8), Y(3, 1.8), 4.3),
                Bone.Ball(X(0, 3.7), Y(0, 3.7), 3.1),
            }, face, 90 + turn, 2);

            // the little pillows the whiskers grow from
            for (int side = -1; side <= 1; side += 2) c.Oval(X(side * 1.25, 4.1), Y(side * 1.25, 4.1), 1.5, 1.1, White, .3, .7);

            for (int side = -1; side <= 1; side += 2) Eye(X(side * 2.95, .1), Y(side * 2.95, .1), side, eyes, lookX, lookY, turn);

            // nose, mouth, whiskers
            c.Oval(X(0, 2.7), Y(0, 2.7), .95, .55, Canvas.Mix(coat.Nose, Dark, .25), 1, 0, turn);
            c.Oval(X(0, 2.6), Y(0, 2.6), .72, .36, coat.Nose, 1, 0, turn);
            c.Oval(X(0, 3.1), Y(0, 3.1), .4, .4, coat.Nose, 1, 0, turn);
            c.Hair(X(0, 3.4), Y(0, 3.4), X(0, 4.3), Y(0, 4.3), .13, Dark, .7, 0, true);
            if (eyes == Look.Wide) c.Oval(X(0, 5.1), Y(0, 5.1), .8, .75, 0xFF8A3F45);
            for (int side = -1; side <= 1; side += 2)
            {
                c.Hair(X(0, 4.3), Y(0, 4.3), X(side * 1.7, 4.4), Y(side * 1.7, 4.4), .14, Dark, .7, .4, true);
                for (int i = 0; i < 3; i++)
                {
                    c.Oval(X(side * (1.3 + i * .4), 3.7 + i % 2 * .5), Y(side * (1.3 + i * .4), 3.7 + i % 2 * .5), .13, .13, Dark, .5);
                    double wy = 2.6 + i * 1.5;
                    c.Hair(X(side * 1.9, 3.7 + i * .3), Y(side * 1.9, 3.7 + i * .3), X(side * 9.3, wy), Y(side * 9.3, wy), .09, White, .85, -.35);
                }
            }
        }

        /// <summary>Flat brow, small heavy-lidded eyes, broad nose bridge and full whisker pads.</summary>
        void RealHead(Func<double, double, double> X, Func<double, double, double> Y, double cx, double cy, double ca, double sa,
                      Look eyes, double lookX, double lookY, double turn)
        {
            Coat k = coat;
            Func<double, double, double, double, double, double, Bone> bone = (x0, y0, r0, x1, y1, r1) => new Bone(X(x0, y0), Y(x0, y0), r0, X(x1, y1), Y(x1, y1), r1);
            for (int side = -1; side <= 1; side += 2)
            {
                c.Fur(new[] { bone(side * 3.7, -3.2, 2.7, side * 5.9, -8.8, .5) }, (x, y) => Canvas.Mix(Ticked(x, y, 0, 0), k.Marks, .22), 90, 1, .2);
                c.Fur(new[] { bone(side * 4.2, -3.9, 1.75, side * 5.75, -7.6, .3) }, (x, y) => Canvas.Mix(0xFFB98577, k.Marks, .2 + (cy - 3.2 - y) * -.12), 90, 1, .1);
                for (int i = 0; i < 5; i++)
                    c.Hair(X(side * (2.5 + i * .45), -3.6), Y(side * (2.5 + i * .45), -3.6), X(side * (4.1 + i * .42), -6.7 + i * .5), Y(side * (4.1 + i * .42), -6.7 + i * .5), .11, k.Belly, .7, 0, true);
            }

            Func<double, double, uint> face = (x, y) =>
            {
                double dx = x - cx, dy = y - cy, u = dx * ca + dy * sa, v = dy * ca - dx * sa, au = Math.Abs(u);
                double fuzz = Canvas.Noise(u * 1.5, v * 1.1) * .5;
                uint fur = Ticked(u + 60, v, 0, 0);
                double brow = v < -1.6 ? Math.Max(0, Math.Cos(u * 3.3 + fuzz * 1.4) * 1.2 - .35) * Math.Min(1, (-1.6 - v) * .8) : 0;      // the tabby M
                double cheek = au > 3.6 && v > -.6 ? Math.Max(0, Math.Sin(v * 2.1 - au * 1.1 + fuzz) * 1.1 - .2) : 0;
                double socket = Math.Max(0, 1 - Math.Sqrt((au - 2.5) * (au - 2.5) / 4.2 + (v - .9) * (v - .9) / 2.2));                  // shadow round the eyes
                fur = Canvas.Mix(fur, k.Marks, Math.Min(.62, Math.Max(Math.Max(brow, cheek * .8), socket * .75)));
                double above = Math.Max(0, 1 - Math.Sqrt((au - 2.7) * (au - 2.7) / 2.6 + (v + 1.35) * (v + 1.35) / .5));                // pale strip over each eye
                double bridge = Math.Max(0, 1 - au / 1.25) * Math.Max(0, Math.Min(1, (v + .6) * .8));
                double muzzle = 1 - Math.Sqrt(u * u / 9.5 + (v - 4.2) * (v - 4.2) / 4.2) + fuzz * .3;
                return Canvas.Mix(fur, Canvas.Mix(k.Belly, White, .3), Math.Max(Math.Max(above * .75, bridge * .4), Math.Min(.95, muzzle * 3.4)));
            };
            c.Fur(new[]
            {
                bone(-.8, -.9, 5, .8, -.9, 5), bone(-2.3, 1.2, 3.9, 2.3, 1.2, 3.9), bone(-.9, 3.4, 2.5, .9, 3.4, 2.5),
            }, face, 90 + turn, 2, .4);

            // nose bridge and whisker pads stand out from the face
            for (int side = -1; side <= 1; side += 2)
            {
                c.Hair(X(side * 1.05, .2), Y(side * 1.05, .2), X(side * 1.0, 2.2), Y(side * 1.0, 2.2), .4, k.Marks, .22, 0, true);
                c.Oval(X(side * 1.15, 3.9), Y(side * 1.15, 3.9), 1.25, .85, White, .3, .7);
                RealEye(X(side * 2.65, .25), Y(side * 2.65, .25), side, eyes, lookX, lookY, turn);
            }

            c.Paint(cx - 6, cy - 2, cx + 6, cy + 6, (x, y) =>
            {
                double dx = x - cx, dy = y - cy, u = Math.Abs(dx * ca + dy * sa), v = dy * ca - dx * sa - 2.35;
                if (v < 0 || v > 1.25) return 0;
                double wide = v < .45 ? .98 - v * .2 : .89 * (1 - (v - .45) / .85);
                if (u > wide) return 0;
                bool nostril = Math.Abs(u - .55) < .2 && v > .38 && v < .68;
                return nostril ? 0xFF4A2A26 : u > wide - .16 || v < .13 ? Canvas.Mix(k.Nose, Dark, .5) : Canvas.Mix(k.Nose, 0xFFD9A596, .45 - v * .5);
            });
            c.Hair(X(0, 3.5), Y(0, 3.5), X(0, 4.3), Y(0, 4.3), .12, Dark, .65, 0, true);
            if (eyes == Look.Wide) c.Oval(X(0, 5), Y(0, 5), .75, .6, 0xFF7A3A40);
            for (int side = -1; side <= 1; side += 2)
            {
                c.Hair(X(0, 4.3), Y(0, 4.3), X(side * 1.75, 4.65), Y(side * 1.75, 4.65), .13, Dark, .6, .22, true);
                for (int i = 0; i < 5; i++)
                {
                    if (i < 4) c.Oval(X(side * (1 + i * .33), 3.55 + i % 2 * .45), Y(side * (1 + i * .33), 3.55 + i % 2 * .45), .1, .1, Dark, .55);
                    double len = 9.2 - Math.Abs(i - 1.5) * .7, wy = 2.3 + i * 1.25;
                    c.Hair(X(side * 1.6, 3.6 + i * .2), Y(side * 1.6, 3.6 + i * .2), X(side * len, wy), Y(side * len, wy), .06, 0xFFFFFBF4, .85, -.45);
                }
            }
        }

        void RealEye(double x, double y, int side, Look eyes, double lookX, double lookY, double turn)
        {
            double tilt = (turn - side * 13) * Math.PI / 180, ca = Math.Cos(tilt), sa = Math.Sin(tilt);
            if (eyes == Look.Closed || eyes == Look.Happy)
            {
                c.Hair(x - 1.35 * ca, y - 1.35 * sa + .2, x + 1.35 * ca, y + 1.35 * sa + .2, .22, Dark, .9, eyes == Look.Happy ? -.5 : .5, true);
                return;
            }
            double upper = eyes == Look.Wide ? 1.15 : .62, lower = eyes == Look.Wide ? 1.05 : .85, slit = eyes == Look.Wide ? .75 : .3;
            double px = lookX * .3 + side * -.08, py = lookY * .15 + .05;
            c.Paint(x - 2.2, y - 2, x + 2.2, y + 2, (sx, sy) =>
            {
                double dx = sx - x, dy = sy - y, u = dx * ca + dy * sa, v = dy * ca - dx * sa, w = 1 - u * u / 2.6;
                if (w <= 0) return 0;
                double top = -upper * Math.Sqrt(w), bottom = lower * w;
                if (v < top - .26 || v > bottom + .16) return 0;
                double edge = Math.Abs(u) > 1.38 ? 1 : 0;
                if (v < top + .05 || v > bottom || edge > 0) return Dark;                       // eyeliner, heaviest on the upper lid
                double r = Math.Sqrt((u - px) * (u - px) + (v - py) * (v - py));
                double gx = u - px + .38, gy = v - top - .42;
                if (gx * gx + gy * gy < .045) return White;
                if (Math.Abs(u - px) < slit * Math.Sqrt(Math.Max(0, 1 - (v - py) * (v - py) / 1.2))) return 0xFF0B0A0B;
                uint iris = Canvas.Mix(0xFFC2B667, coat.Eyes, r * 1.3 - .2);
                return Canvas.Mix(Canvas.Mix(iris, 0xFF3A4024, (r - .85) * 1.6), Dark, .55 - (v - top) * 1.1);   // the lid throws a shadow
            });
        }

        void Eye(double x, double y, int side, Look eyes, double lookX, double lookY, double turn)
        {
            uint lid = coat.Socks ? 0xFF0E0D10 : Canvas.Mix(Dark, coat.Marks, .12);
            if (eyes == Look.Closed || eyes == Look.Happy)
            {
                double sag = eyes == Look.Happy ? -.95 : .8;
                if (coat.Socks) c.Hair(x - 1.6, y + .5, x + 1.6, y + .5, .5, 0xFF77777F, .8, sag, true);          // dark lids vanish on dark fur
                c.Hair(x - 1.6, y + .3, x + 1.6, y + .3, .26, lid, .95, sag, true);
                return;
            }
            double open = eyes == Look.Wide ? 1.65 : 1.3, tilt = turn - side * 12;
            c.Oval(x, y, 2.1, open + .42, lid, 1, 0, tilt);
            c.Oval(x, y, 1.72, open, Canvas.Mix(coat.Eyes, Dark, .3), 1, 0, tilt);
            c.Oval(x, y + .3, 1.45, open * .75, coat.Eyes, 1, .5, tilt);
            c.Oval(x + lookX * .5, y + lookY * .3, eyes == Look.Wide ? .95 : .52, open * .92, 0xFF0C0A0C);
            c.Oval(x - .5 + lookX * .3, y - .5, .36, .36, White, .95);
        }

        // ---- extras ----

        void SantaHat(double x, double y)
        {
            Func<double, double, double, double, double, double, Bone> bone = (x0, y0, r0, x1, y1, r1) => new Bone(x + x0, y + y0, r0, x + x1, y + y1, r1);
            c.Fur(new[] { bone(0, -1.4, 4, 1.5, -5.4, 2.4), bone(1.5, -5.4, 2.4, 5, -7.2, 1.4), bone(5, -7.2, 1.4, 8, -4.4, .8) }, (a, b) => Red, 60, 1.5, .1);
            c.Fur(new[] { bone(-4.2, .1, 1.35, 4.2, .1, 1.35) }, (a, b) => 0xFFF7F4F0, 20, 1, .6);
            c.Fur(new[] { bone(8.4, -3.4, 1.6, 8.4, -3.4, 1.6) }, (a, b) => 0xFFF7F4F0, 20, 1, .6);
        }

        void DrawCanopy(double t)
        {
            double open = Math.Min(1, 0.3 + t * 2.5);          // unfolds as it catches the air
            const double cx = 26.5, brim = -5;
            double rx = 23 * open, ry = 21 * open;
            foreach (double s in new[] { -.95, -.4, .4, .95 }) c.Hair(cx + s * rx, brim - 1, cx + Math.Sign(s) * 10.7, 20, .14, 0xFF4A4348, .9);
            c.Paint(cx - rx, brim - ry, cx + rx, brim, (x, y) =>
            {
                double u = (x - cx) / rx, v = (y - brim) / ry;
                if (u * u + v * v > 1 || y > brim - 2.2 * Math.Abs(Math.Cos(u * Math.PI * 2.5))) return 0;
                double half = Math.Sqrt(Math.Max(.0001, 1 - v * v)), across = (u / half + 1) * 2.5, fold = across - Math.Floor(across);
                uint cloth = (int)Math.Floor(across) % 2 == 0 ? Heart : 0xFFFAF6F2;
                double shade = .1 + .3 * Math.Max(0, u) + .22 * (1 + v) + .3 * Math.Pow(Math.Abs(fold - .5) * 2, 4);
                return Canvas.Mix(cloth, 0xFF5A2A48, shade * .75);
            });
        }

        void DrawZs(double t, bool faceLeft)
        {
            for (int i = 0; i < 2; i++)
            {
                double u = (t / 2.4 + i * 0.5) % 1, s = 2.6 + u * 1.8, x = (faceLeft ? 7 : 40) + u * 5, y = 24 - u * 17;
                double fade = Math.Min(1, Math.Min(u * 6, (1 - u) * 4));
                for (int pass = 0; pass < 2; pass++)            // dark edge keeps it readable on any wallpaper
                {
                    uint ink = pass == 0 ? 0xFF3C4568 : White;
                    double w = pass == 0 ? .85 : .38;
                    c.Hair(x, y, x + s, y, w, ink, fade); c.Hair(x + s, y, x, y + s, w, ink, fade); c.Hair(x, y + s, x + s, y + s, w, ink, fade);
                }
            }
        }

        void DrawHearts(double t)
        {
            for (int i = 0; i < 3; i++)
            {
                double u = (t / 1.4 + i / 3.0) % 1, x = 6 + i * 20 + Math.Sin(u * 6 + i) * 1.5, y = 20 - u * 20, s = 2.4 * Math.Min(1, u * 5);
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
