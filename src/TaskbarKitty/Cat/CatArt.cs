using System;

namespace TaskbarKitty
{
    public enum Pose { Sit, Walk, Sleep, Groom, Happy, Held, Fall, Parachute }

    public sealed class Coat
    {
        public readonly string Name;
        public readonly uint Fur, Shade, Belly, Marks, Outline, Eyes;
        public readonly bool Stripes, Patches;

        Coat(string name, uint fur, uint shade, uint belly, uint marks, uint outline, uint eyes,
             bool stripes = false, bool patches = false)
        {
            Name = name; Fur = fur; Shade = shade; Belly = belly; Marks = marks;
            Outline = outline; Eyes = eyes; Stripes = stripes; Patches = patches;
        }

        public static readonly Coat[] All =
        {
            new Coat("Orange tabby", 0xFFF6A851, 0xFFE08B38, 0xFFFFF0DA, 0xFFD5752B, 0xFF5B3220, 0xFF35251F, stripes: true),
            new Coat("Grey tabby",   0xFFA9B0BD, 0xFF8D95A5, 0xFFF1F3F7, 0xFF6F7788, 0xFF363B49, 0xFF23262F, stripes: true),
            new Coat("Tuxedo",       0xFF474859, 0xFF383948, 0xFFFFFFFF, 0xFF474859, 0xFF16161F, 0xFFC9E86B),
            new Coat("Calico",       0xFFFFF8EE, 0xFFE9DCCB, 0xFFFFFFFF, 0xFFF0A04B, 0xFF55403A, 0xFF33272A, patches: true),
            new Coat("White",        0xFFFFFFFF, 0xFFE2E5EE, 0xFFFFFFFF, 0xFFFFFFFF, 0xFF5B5F70, 0xFF4B8FD0),
        };
    }

    /// <summary>Draws the cat into a small pixel buffer. No Windows code here, so it can be previewed anywhere.</summary>
    public sealed class CatArt
    {
        /// <summary>The cat fits in W x CatH. Sky is the room above her for the parachute, at negative y.</summary>
        public const int W = 52, CatH = 48, Sky = 28, H = CatH + Sky;
        const int Ground = CatH - 2;               // last fur row; the outline below it touches the taskbar
        const uint Pink = 0xFFF58FA0, Blush = 0xFFFFB3AE, White = 0xFFFFFFFF, Red = 0xFFE0404F, Heart = 0xFFFF5C7A;

        readonly uint[] px = new uint[W * H];
        readonly bool[] mask = new bool[W * H];
        Coat coat = Coat.All[0];

        /// <param name="t">Seconds spent in this pose.</param>
        /// <param name="lookX">Where the eyes point, -1 to 1, in screen direction.</param>
        public uint[] Render(Pose pose, double t, bool faceLeft, int lookX, int lookY, Coat c, bool santaHat)
        {
            coat = c;
            Array.Clear(px, 0, px.Length);
            if (faceLeft) lookX = -lookX;

            switch (pose)
            {
                case Pose.Walk: DrawWalk(t, santaHat); break;
                case Pose.Sleep: DrawSleep(t, santaHat); break;
                case Pose.Held: DrawHeld(t, santaHat); break;
                case Pose.Parachute: DrawParachute(t, santaHat); break;
                case Pose.Fall: DrawHeld(t * 2, santaHat); break;
                default: DrawSit(pose, t, lookX, lookY, santaHat); break;
            }

            if (faceLeft) Mirror();
            if (pose == Pose.Sleep) DrawZs(t, faceLeft);
            if (pose == Pose.Happy) DrawHearts(t);
            return px;
        }

        // ---- poses ----

        void DrawSit(Pose pose, double t, int lookX, int lookY, bool hat)
        {
            double swish = Math.Sin(t * (pose == Pose.Happy ? 6 : 2));
            Tail(17, Ground - 2, 8, Ground - 4, 6 + swish * 2, Ground - 14, 9 + swish * 3, Ground - 19);

            Begin();
            Ellipse(25, Ground - 8, 9.5, 9);
            Rect(17, Ground - 4, 33, Ground);
            Flush(coat.Fur);
            BodyMarks(18, Ground - 10);
            Tint(28, Ground - 9, 5, 7, coat.Belly);

            Paw(24, Ground - 1);
            bool groom = pose == Pose.Groom;
            if (!groom) Paw(31, Ground - 1);

            int bob = pose == Pose.Happy ? (int)Math.Round(Math.Abs(Math.Sin(t * 6))) : 0;
            if (groom)
            {
                int lick = Math.Sin(t * 7) > 0 ? 1 : 0;
                Head(27, 21 + lick, Eyes.Closed, 0, 0, hat);
                Begin();
                Line(32, Ground - 9, 32, 28 + lick, 2);
                Flush(coat.Belly);
                Set(30, 26 + lick, Pink); Set(31, 26 + lick, Pink);
            }
            else
            {
                Eyes e = pose == Pose.Happy ? Eyes.Happy : t % 3.7 > 3.55 ? Eyes.Closed : Eyes.Open;
                Head(27, 21 - bob, e, lookX, lookY, hat);
            }
        }

        void DrawWalk(double t, bool hat)
        {
            double p = t * 9;
            int bob = Math.Sin(p * 2) > 0 ? 1 : 0;
            double sway = Math.Sin(t * 4);
            Tail(11, 33, 5, 31, 4 + sway, 24, 7 + sway * 2, 18);

            Leg(15, Math.Sin(p + Math.PI), coat.Shade);
            Leg(29, Math.Sin(p), coat.Shade);
            Begin();
            Ellipse(21, 34 - bob, 12, 6.5);
            Flush(coat.Fur);
            BodyMarks(14, 31 - bob);
            Leg(12, Math.Sin(p), coat.Fur);
            Leg(26, Math.Sin(p + Math.PI), coat.Fur);
            // Hide the seam between the near legs and the body.
            Fill(12, 34 - bob, 3, 3, coat.Fur); Fill(26, 34 - bob, 3, 3, coat.Fur);
            Head(34, 24 - bob, t % 3.1 > 2.95 ? Eyes.Closed : Eyes.Open, 1, 0, hat);
        }

        void DrawSleep(double t, bool hat)
        {
            double breath = Math.Sin(t * 1.8) * 0.7;
            Begin();
            Ellipse(22, Ground - 6, 15, 7 + breath);
            Rect(12, Ground - 3, 33, Ground);
            Flush(coat.Fur);
            BodyMarks(14, Ground - 9);
            Head(34, Ground - 9, Eyes.Closed, 0, 0, hat);
            Tail(9, Ground - 2, 14, Ground - 1, 21, Ground - 1, 27, Ground - 2);
        }

        void DrawParachute(double t, bool hat)
        {
            double open = Math.Min(1, 0.3 + t * 2.5);          // unfolds as it catches the air
            const int cx = 27, brim = -5;
            double rx = 22 * open, ry = 20 * open;

            foreach (double s in new[] { -0.95, -0.4, 0.4, 0.95 })
                for (int i = 0; i <= 60; i++)
                {
                    double u = i / 60.0, from = cx + s * rx, to = cx + Math.Sign(s) * 11;
                    Set((int)Math.Round(from + (to - from) * u), (int)Math.Round(brim - 1 + (28 - brim) * u), coat.Outline);
                }

            Begin();
            for (int x = 0; x < W; x++)
            {
                double u = (x - cx) / rx;
                if (Math.Abs(u) > 1) continue;
                int bottom = brim - (int)Math.Round(2 * Math.Abs(Math.Cos(u * Math.PI * 2.5)));
                for (int y = (int)Math.Round(brim - ry * Math.Sqrt(1 - u * u)); y <= bottom; y++) Mark(x, y);
            }
            Flush(White);
            for (int y = -Sky; y <= brim; y++)
            {
                double half = rx * Math.Sqrt(Math.Max(0, 1 - Math.Pow((y - brim) / ry, 2)));
                for (int x = 0; x < W; x++)
                {
                    int panel = (int)Math.Floor(((x - cx) / Math.Max(1, half) + 1) * 2.5);
                    if (panel % 2 == 0) TintRect(x, y, x, y, Heart);
                }
            }
            DrawHeld(t * 0.6, hat, true);
        }

        void DrawHeld(double t, bool hat, bool floating = false)
        {
            double s = Math.Sin(t * 5) * 1.5;
            Tail(26, 37, 24 - s, 42, 19 - s * 2, 43, 17 - s * 2, 38);
            Begin();
            Line(22, 38, 21 + s, Ground - 2, 2);
            Line(31, 38, 32 + s, Ground - 2, 2);
            Flush(coat.Belly);
            Begin();
            Ellipse(26.5, 32, 7, 9);
            Flush(coat.Fur);
            BodyMarks(20, 30);
            Tint(26.5, 33, 4, 7, coat.Belly);
            Begin();
            double hand = floating ? 23 : 33, reach = floating ? 5 : 2;    // paws up, holding the strings
            Line(20, 28, 20 - reach - s * .5, hand, 2);
            Line(33, 28, 33 + reach - s * .5, hand, 2);
            Flush(coat.Belly);
            Head(27, 18, floating ? t % 2 > 1.85 ? Eyes.Closed : Eyes.Open : Eyes.Wide, 0, floating ? 1 : 0, hat);
        }

        // ---- parts ----

        enum Eyes { Open, Closed, Happy, Wide }

        void Head(int cx, int cy, Eyes eyes, int lookX, int lookY, bool hat)
        {
            Begin();
            Ellipse(cx, cy, 11, 8.5);
            Triangle(cx - 10, cy - 3, cx - 9, cy - 13, cx - 2, cy - 7);
            Triangle(cx + 10, cy - 3, cx + 9, cy - 13, cx + 2, cy - 7);
            Flush(coat.Fur);

            if (coat.Patches)
            {
                Tint(cx - 8, cy - 7, 6, 6, coat.Marks);
                Tint(cx + 9, cy - 8, 5, 5, 0xFF5A4A4C);
            }
            if (coat.Stripes)
                for (int i = -1; i <= 1; i++)
                    TintRect(cx + i * 3, cy - 8, cx + i * 3, cy - (i == 0 ? 4 : 5), coat.Marks);
            for (int side = -1; side <= 1; side += 2)
            {
                Set(cx + side * 8, cy - 9, Pink); Set(cx + side * 8, cy - 8, Pink);
                Set(cx + side * 7, cy - 8, Pink); Set(cx + side * 7, cy - 7, Pink);
            }
            Tint(cx, cy + 5, 5, 3.6, coat.Belly);

            uint lid = coat.Name == "Tuxedo" ? 0xFFC4C6D6 : coat.Outline;   // dark lids vanish on dark fur

            for (int side = -1; side <= 1; side += 2)
            {
                int ex = cx + side * 5, ey = cy;
                if (eyes == Eyes.Closed)
                {
                    Set(ex - 1, ey + 1, lid); Set(ex, ey + 2, lid); Set(ex + 1, ey + 1, lid);
                }
                else if (eyes == Eyes.Happy)
                {
                    Set(ex - 1, ey + 1, lid); Set(ex, ey, lid); Set(ex + 1, ey + 1, lid);
                }
                else
                {
                    int r = eyes == Eyes.Wide ? 2 : 1;
                    int x = ex + lookX, y = ey + lookY;
                    for (int dy = -r; dy <= 2; dy++)
                        for (int dx = -1; dx <= 1; dx++) Set(x + dx, y + dy, coat.Eyes);
                    if (coat.Name == "Tuxedo" || coat.Name == "White")
                        for (int dy = -r + 1; dy <= 1; dy++) Set(x, y + dy, 0xFF16161F);
                    Set(x - 1, y - r, White);
                }
                Set(cx + side * 8, cy + 3, Blush); Set(cx + side * 7, cy + 3, Blush);
            }

            Set(cx - 1, cy + 3, Pink); Set(cx, cy + 3, Pink); Set(cx + 1, cy + 3, Pink); Set(cx, cy + 4, Pink);
            if (eyes == Eyes.Wide) { Set(cx, cy + 6, coat.Outline); Set(cx - 1, cy + 6, coat.Outline); Set(cx + 1, cy + 6, coat.Outline); }
            else { Set(cx - 1, cy + 5, coat.Outline); Set(cx + 1, cy + 5, coat.Outline); Set(cx - 2, cy + 5, coat.Outline); Set(cx + 2, cy + 5, coat.Outline); }

            if (hat) SantaHat(cx, cy - 8);
        }

        void SantaHat(int cx, int y)
        {
            uint keep = coat.Outline;
            Begin();
            Triangle(cx - 6, y, cx + 6, y, cx + 3, y - 9);
            Line(cx + 3, y - 8, cx + 8, y - 5, 1);
            Flush(Red, keep);
            Begin(); Rect(cx - 6, y - 1, cx + 6, y + 1); Flush(White, keep);
            Begin(); Ellipse(cx + 9, y - 4, 1.6, 1.6); Flush(White, keep);
        }

        void Paw(int cx, int cy)
        {
            Begin(); Rect(cx - 2, cy - 1, cx + 2, cy + 1); Flush(coat.Belly);
        }

        void Leg(int x, double swing, uint color)
        {
            int lift = swing > 0.3 ? 1 : 0;
            double foot = x + swing * 3;
            Begin(); Line(x, 36, foot, Ground - 1 - lift, 1.5); Flush(color);
            Tint(foot, Ground - lift, 3, 1.6, coat.Belly);
        }

        void Tail(double x0, double y0, double x1, double y1, double x2, double y2, double x3, double y3)
        {
            Begin();
            for (int i = 0; i <= 40; i++)
            {
                double u = i / 40.0, v = 1 - u;
                Ellipse(v * v * v * x0 + 3 * v * v * u * x1 + 3 * v * u * u * x2 + u * u * u * x3,
                        v * v * v * y0 + 3 * v * v * u * y1 + 3 * v * u * u * y2 + u * u * u * y3, 1.6, 1.6);
            }
            Flush(coat.Patches ? coat.Marks : coat.Fur);
            Tint(x3, y3, 3, 3, coat.Stripes ? coat.Marks : coat.Patches ? coat.Marks : coat.Belly);
        }

        void BodyMarks(int x, int y)
        {
            if (coat.Stripes)
                for (int i = 0; i < 3; i++) TintRect(x + i * 4, y - 6, x + i * 4 + 1, y + 1 - i % 2, coat.Marks);
            else if (coat.Patches)
            {
                Tint(x + 1, y, 5, 5, coat.Marks);
                Tint(x + 11, y - 1, 4, 4, 0xFF5A4A4C);
            }
        }

        // ---- floating bits ----

        void DrawZs(double t, bool faceLeft)
        {
            for (int i = 0; i < 2; i++)
            {
                double u = (t / 2.4 + i * 0.5) % 1;
                int size = u < 0.5 ? 3 : 4;
                int x = (faceLeft ? 8 : 40) + (int)(u * 6), y = 22 - (int)(u * 17);
                for (int k = -1; k <= size; k++)          // dark edge keeps it readable on any wallpaper
                    for (int j = -1; j <= size; j++) Set(x + k, y + j, 0xFF4A5478);
                for (int k = 0; k < size; k++)
                {
                    Set(x + k, y, White); Set(x + k, y + size - 1, White); Set(x + size - 1 - k, y + k, White);
                }
            }
        }

        void DrawHearts(double t)
        {
            string[] shape = { ".#.#.", "#####", "#####", ".###.", "..#.." };
            for (int i = 0; i < 3; i++)
            {
                double u = (t / 1.4 + i / 3.0) % 1;
                int x = 3 + i * 20 + (int)Math.Round(Math.Sin(u * 6 + i) * 1.5), y = 20 - (int)(u * 20);
                for (int r = 0; r < 5; r++)
                    for (int k = 0; k < 5; k++)
                        if (shape[r][k] == '#') Set(x + k, y + r, r == 1 && k == 1 ? White : Heart);
            }
        }

        // ---- tiny rasteriser: shapes collect in a mask, Flush outlines and fills them ----

        static int At(int x, int y) { return (y + Sky) * W + x; }
        void Begin() { Array.Clear(mask, 0, mask.Length); }

        void Flush(uint fill) { Flush(fill, coat.Outline); }

        void Flush(uint fill, uint outline)
        {
            for (int y = -Sky; y < CatH; y++)
                for (int x = 0; x < W; x++)
                {
                    if (mask[At(x, y)]) px[At(x, y)] = fill;
                    else if (M(x - 1, y) || M(x + 1, y) || M(x, y - 1) || M(x, y + 1)) px[At(x, y)] = outline;
                }
        }

        bool M(int x, int y) { return x >= 0 && y >= -Sky && x < W && y < CatH && mask[At(x, y)]; }
        void Mark(int x, int y) { if (x >= 0 && y >= -Sky && x < W && y <= Ground) mask[At(x, y)] = true; }
        void Set(int x, int y, uint c) { if (x >= 0 && y >= -Sky && x < W && y < CatH) px[At(x, y)] = c; }

        static bool In(double x, double y, double cx, double cy, double rx, double ry)
        {
            double a = (x - cx) / rx, b = (y - cy) / ry;
            return a * a + b * b <= 1;
        }

        void Ellipse(double cx, double cy, double rx, double ry)
        {
            for (int y = (int)(cy - ry) - 1; y <= cy + ry + 1; y++)
                for (int x = (int)(cx - rx) - 1; x <= cx + rx + 1; x++)
                    if (In(x, y, cx, cy, rx, ry)) Mark(x, y);
        }

        void Rect(int x0, int y0, int x1, int y1)
        {
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) Mark(x, y);
        }

        void Line(double x0, double y0, double x1, double y1, double r)
        {
            for (int i = 0; i <= 30; i++) Ellipse(x0 + (x1 - x0) * i / 30, y0 + (y1 - y0) * i / 30, r, r);
        }

        void Triangle(int ax, int ay, int bx, int by, int cx, int cy)
        {
            for (int y = Math.Min(ay, Math.Min(by, cy)); y <= Math.Max(ay, Math.Max(by, cy)); y++)
                for (int x = Math.Min(ax, Math.Min(bx, cx)); x <= Math.Max(ax, Math.Max(bx, cx)); x++)
                {
                    int d1 = (bx - ax) * (y - ay) - (by - ay) * (x - ax);
                    int d2 = (cx - bx) * (y - by) - (cy - by) * (x - bx);
                    int d3 = (ax - cx) * (y - cy) - (ay - cy) * (x - cx);
                    if ((d1 >= 0 && d2 >= 0 && d3 >= 0) || (d1 <= 0 && d2 <= 0 && d3 <= 0)) Mark(x, y);
                }
        }

        /// <summary>Colours an ellipse, but only inside the shape flushed last.</summary>
        void Tint(double cx, double cy, double rx, double ry, uint c)
        {
            for (int y = -Sky; y < CatH; y++) for (int x = 0; x < W; x++)
                if (mask[At(x, y)] && In(x, y, cx, cy, rx, ry)) px[At(x, y)] = c;
        }

        void TintRect(int x0, int y0, int x1, int y1, uint c)
        {
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) if (M(x, y)) px[At(x, y)] = c;
        }

        void Fill(double cx, double cy, double rx, double ry, uint c)
        {
            for (int y = -Sky; y < CatH; y++) for (int x = 0; x < W; x++) if (In(x, y, cx, cy, rx, ry)) px[At(x, y)] = c;
        }

        void Mirror()
        {
            for (int y = 0; y < H; y++) Array.Reverse(px, y * W, W);
        }
    }
}
