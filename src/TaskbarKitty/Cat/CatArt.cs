using System;

namespace TaskbarKitty
{
    public enum Pose { Sit, Walk, Sleep, Groom, Happy, Held, Fall, Parachute }

    public enum Hat { None, Winter, Summer, Autumn }

    public static class Season
    {
        /// <summary>The hat for the time of year. Spring is bareheaded.</summary>
        public static Hat HatFor(DateTime day)
        {
            int m = day.Month;
            return m == 12 || m <= 2 ? Hat.Winter : m <= 5 ? Hat.None : m <= 8 ? Hat.Summer : Hat.Autumn;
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
        const double Ground = CatH + .15;           // just enough for the paws to touch the taskbar
        const uint White = 0xFFFFFFFF, Heart = 0xFFE0506A;

        Canvas c;

        /// <param name="t">Seconds spent in this pose.</param>
        /// <param name="scale">Screen pixels per unit.</param>
        /// <returns>ARGB pixels, W * scale wide and H * scale high.</returns>
        public uint[] Render(Pose pose, double t, bool faceLeft, Hat hat, int scale)
        {
            if (c == null || c.K != scale) c = new Canvas(scale); else c.Clear();

            switch (pose)
            {
                case Pose.Walk: DrawWalk(t, hat); break;
                case Pose.Sleep: DrawSleep(t, hat); break;
                case Pose.Groom: DrawGroom(t, hat); break;
                case Pose.Happy: DrawHappy(t, hat); break;
                case Pose.Held: DrawSitting(t, hat, Math.Sin(t * 5) * 5); break;
                case Pose.Fall: DrawSitting(t, hat, Math.Sin(t * 10) * 5); break;
                case Pose.Parachute: DrawCanopy(t); DrawSitting(t, hat, Math.Sin(t * 2) * 3); break;
                default: DrawSitting(t, hat, 0); break;
            }

            if (faceLeft) c.Mirror();
            if (pose == Pose.Sleep) DrawZs(t, faceLeft);
            if (pose == Pose.Happy) DrawHearts(t);
            return c.ToPixels();
        }

        // ---- poses. Points are in sheet pixels, measured on the drawing itself ----

        /// <param name="swing">Degrees she swings by the scruff of her neck when she is off the ground.</param>
        void DrawSitting(double t, Hat hat, double swing)
        {
            var p = Sprites.Sitting;
            const double x = 25, neckX = 160, neckY = 115;
            double left = x - p.W / 2.0 / Part.Density, neck = Ground - (p.H - neckY) / Part.Density;
            Bend breathe = swing != 0 ? (Bend)null : (ref double u, ref double v) => v += Breath(t, v, neckY, p.H);
            c.Sprite(p, neckX, neckY, left + neckX / Part.Density, neck, swing, 1, 1, breathe);
            // the lids and the hat hang from the same point as the drawing, so everything moves together
            if (t % 4.3 > 4.1) c.Sprite(Sprites.Lids, neckX - 113, neckY - 57, left + neckX / Part.Density, neck, swing);
            Wear(hat, p, neckX, neckY, left + neckX / Part.Density, neck, swing, 163, 40, 0, 1);
        }

        void DrawHappy(double t, Hat hat)
        {
            var p = Sprites.Petted;
            double lean = Math.Sin(t * 4) * 2, x = 25;
            c.Sprite(p, p.W / 2.0, p.H, x, Ground, 0, 1.08, 1, (ref double u, ref double v) => u -= lean * 3 * Math.Max(0, 1 - v / 260));
            double shift = lean * 3 * Math.Max(0, 1 - 50 / 260.0);
            Wear(hat, p, p.W / 2.0, p.H, x, Ground, 0, 126 + shift, 52, -9, 1.08);
        }

        void DrawGroom(double t, Hat hat)
        {
            var p = Sprites.Washing;
            double nod = Math.Sin(t * 6) * 2.5;
            Func<double, double> much = v => Math.Max(0, Math.Min(1, (190 - v) / 70));      // the head nods, the body stays
            c.Sprite(p, p.W / 2.0, p.H, 25, Ground, 0, 1.06, 1, (ref double u, ref double v) => v -= nod * much(v));
            Wear(hat, p, p.W / 2.0, p.H, 25, Ground, 0, 203, 46 + nod, 13, 1.06);
        }

        void DrawSleep(double t, Hat hat)
        {
            double breath = 1 + Math.Sin(t * 1.8) * .012;
            Part p; double hx, hy, turn;
            if (t < 4) { p = Sprites.Loaf; hx = 97; hy = 45; turn = 0; }                    // settles down first
            else if (t % 50 > 27) { p = Sprites.Stretched; hx = 314; hy = 47; turn = 16; }  // rolls over now and then
            else if (hat == Hat.Winter) { p = Sprites.CurledHat; hx = hy = turn = 0; }
            else { p = Sprites.Curled; hx = 250; hy = 90; turn = 32; }
            c.Sprite(p, p.W / 2.0, p.H, 26, Ground, 0, 1, breath);
            if (p != Sprites.CurledHat) Wear(hat, p, p.W / 2.0, p.H, 26, Ground, 0, hx, p.H + (hy - p.H) * breath, turn, 1);
        }

        void DrawWalk(double t, Hat hat)
        {
            var p = Sprites.Walking;
            double phase = t * 11, bob = Math.Abs(Math.Cos(phase)) * 1.6;
            c.Sprite(p, p.W / 2.0, p.H, 26, Ground, 0, 1, 1, (ref double u, ref double v) =>
            {
                double low = Math.Max(0, Math.Min(1, (v - 138) / 74.0));        // 0 at the belly, 1 at the paws
                v += bob * (1 - low);
                if (low <= 0) return;
                // legs on opposite corners move together, as when a real cat walks briskly
                bool pair = u > 305 + low * 22 || u < 136;
                double step = pair ? phase : phase + Math.PI, lift = Math.Max(0, Math.Cos(step)) * 9;
                u -= Math.Sin(step) * 17 * low * low;
                // the drawing has depth, the taskbar has none: bring every paw down to the same line
                double drop = u > 305 + low * 22 ? 0 : u > 232 ? 5 : u > 136 ? 10 : 8;
                v += (lift - drop) * low;
            });
            Wear(hat, p, p.W / 2.0, p.H, 26, Ground, 0, 368, 62 - bob, 12, .92);
        }

        /// <summary>How far to look down for the colour, so that the chest rises gently and the paws stay put.</summary>
        static double Breath(double t, double v, double top, double bottom)
        {
            double k = Math.Max(0, Math.Min(1, (bottom - v) / (bottom - top)));
            return Math.Sin(t * 2.2) * .9 * k;
        }

        // ---- hats ----

        /// <summary>Puts a hat on the head point (headX, headY) of a drawing that hangs from its joint at (x, y).</summary>
        void Wear(Hat hat, Part p, double jointX, double jointY, double x, double y, double turn, double headX, double headY, double tilt, double size)
        {
            if (hat == Hat.None) return;
            double a = turn * Math.PI / 180, dx = (headX - jointX) * size / Part.Density, dy = (headY - jointY) * size / Part.Density;
            double hx = x + dx * Math.Cos(a) - dy * Math.Sin(a), hy = y + dx * Math.Sin(a) + dy * Math.Cos(a);
            if (hat == Hat.Winter) c.Sprite(Sprites.Santa, 103, 57, hx, hy, turn + tilt, size * 1.06);
            else if (hat == Hat.Summer) c.Sprite(Sprites.Straw, 75, 70, hx, hy, turn + tilt - 4, size * .92);
            else c.Sprite(Sprites.Pumpkin, 60, 78, hx, hy, turn + tilt - 3, size * .8);
        }

        // ---- extras ----

        void DrawCanopy(double t)
        {
            double open = Math.Min(1, 0.3 + t * 2.5);          // unfolds as it catches the air
            const double cx = 27, brim = -5;
            double rx = 23 * open, ry = 21 * open;
            foreach (double s in new[] { -.95, -.4, .4, .95 }) c.Line(cx + s * rx, brim - 1, cx + Math.Sign(s) * 4, 30, .17, 0xFF4A4348, .95);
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
                double u = (t / 2.4 + i * 0.5) % 1, s = 2.6 + u * 1.8, x = (faceLeft ? 5 : 42) + u * 4, y = 13 - u * 17;
                double fade = Math.Min(1, Math.Min(u * 6, (1 - u) * 4));
                for (int pass = 0; pass < 2; pass++)            // dark edge keeps it readable on any wallpaper
                {
                    uint ink = pass == 0 ? 0xFF3C4568 : White;
                    double w = pass == 0 ? .85 : .38;
                    c.Line(x, y, x + s, y, w, ink, fade); c.Line(x + s, y, x, y + s, w, ink, fade); c.Line(x, y + s, x + s, y + s, w, ink, fade);
                }
            }
        }

        void DrawHearts(double t)
        {
            for (int i = 0; i < 3; i++)
            {
                double u = (t / 1.4 + i / 3.0) % 1, x = 6 + i * 20 + Math.Sin(u * 6 + i) * 1.5, y = 16 - u * 20, s = 2.4 * Math.Min(1, u * 5);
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
