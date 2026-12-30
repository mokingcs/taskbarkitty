using System;

namespace TaskbarKitty
{
    /// <summary>Moves a point on a drawing, in sheet pixels, to where its colour should come from.</summary>
    delegate void Bend(ref double x, ref double y);

    /// <summary>A smooth drawing surface measured in cat units, whatever the size on screen.</summary>
    sealed class Canvas
    {
        /// <summary>Pixels per cat unit.</summary>
        public readonly double K;
        readonly int w, h;
        readonly float[] px;            // premultiplied r, g, b, a

        public Canvas(double k)
        {
            K = k; w = (int)(CatArt.W * k); h = (int)(CatArt.H * k);
            px = new float[w * h * 4];
        }

        /// <summary>Where the drawings come from: the coat she is wearing.</summary>
        public Sprites Sheet;

        public void Clear() { Array.Clear(px, 0, px.Length); }

        /// <summary>Draws a sprite with its point (jointX, jointY) at (x, y), turned and sized around that point.</summary>
        /// <param name="keep">How much of each point on the drawing to show, 0 to 1, to cut a piece out of it.</param>
        /// <param name="light">Below 1 for what is in the shade.</param>
        public void Sprite(Part p, double jointX, double jointY, double x, double y, double turn = 0, double size = 1, double tall = 1, Bend bend = null, Func<double, double, double> keep = null, float light = 1)
        {
            double ca = Math.Cos(turn * Math.PI / 180), sa = Math.Sin(turn * Math.PI / 180), d = Part.Density / size;
            double x0 = 1e9, y0 = 1e9, x1 = -1e9, y1 = -1e9, slack = bend == null ? 0 : 4;
            for (int i = 0; i < 4; i++)
            {
                double cx = ((i % 2 == 0 ? 0 : p.W) - jointX) / d, cy = ((i < 2 ? 0 : p.H) - jointY) / d * tall;
                double ux = x + cx * ca - cy * sa, uy = y + cx * sa + cy * ca;
                x0 = Math.Min(x0, ux - slack); x1 = Math.Max(x1, ux + slack); y0 = Math.Min(y0, uy - slack); y1 = Math.Max(y1, uy + slack);
            }
            Bounds(x0, y0, x1, y1, out int px0, out int py0, out int px1, out int py1);
            var sheet = p.Shared ? Sprites.Props : Sheet;
            // Shrinking needs several samples a pixel, or the fur sparkles. Each one already blends two sheet pixels.
            int n = Math.Max(1, (int)Math.Ceiling(d / K / 1.5));
            for (int iy = py0; iy <= py1; iy++)
                for (int ix = px0; ix <= px1; ix++)
                {
                    float r = 0, g = 0, b = 0, a = 0;
                    for (int s = 0; s < n * n; s++)
                    {
                        double dx = (ix + (s % n + .5) / n) / K - x, dy = (iy + (s / n + .5) / n) / K - CatArt.Sky - y;
                        double u = jointX + (dx * ca + dy * sa) * d, v = jointY + (dy * ca - dx * sa) * d / tall;
                        if (bend != null) bend(ref u, ref v);
                        if (keep == null) { sheet.Sample(p, u, v, ref r, ref g, ref b, ref a); continue; }
                        float much = (float)keep(u, v), r1 = 0, g1 = 0, b1 = 0, a1 = 0;
                        if (much <= 0) continue;
                        sheet.Sample(p, u, v, ref r1, ref g1, ref b1, ref a1);
                        r += r1 * much * light; g += g1 * much * light; b += b1 * much * light; a += a1 * much;
                    }
                    if (a > 0) Blend(ix, iy, r / (n * n), g / (n * n), b / (n * n), a / (n * n));
                }
        }

        public void Line(double x0, double y0, double x1, double y1, double width, uint c, double alpha = 1)
        {
            double r = width + 1, bx = x1 - x0, by = y1 - y0, len = Math.Max(1e-9, bx * bx + by * by);
            Bounds(Math.Min(x0, x1) - r, Math.Min(y0, y1) - r, Math.Max(x0, x1) + r, Math.Max(y0, y1) + r, out int px0, out int py0, out int px1, out int py1);
            for (int iy = py0; iy <= py1; iy++)
                for (int ix = px0; ix <= px1; ix++)
                {
                    double x = (ix + .5) / K, y = (iy + .5) / K - CatArt.Sky;
                    double u = Math.Max(0, Math.Min(1, ((x - x0) * bx + (y - y0) * by) / len));
                    double dx = x - x0 - u * bx, dy = y - y0 - u * by;
                    double cover = Math.Max(0, Math.Min(1, (width - Math.Sqrt(dx * dx + dy * dy)) * K + .5));
                    if (cover > 0) Over(ix, iy, c, cover * alpha);
                }
        }

        /// <summary>Colours every point the function returns a colour for.</summary>
        public void Paint(double x0, double y0, double x1, double y1, Func<double, double, uint> at)
        {
            Bounds(x0, y0, x1, y1, out int px0, out int py0, out int px1, out int py1);
            for (int iy = py0; iy <= py1; iy++)
                for (int ix = px0; ix <= px1; ix++)
                {
                    float r = 0, g = 0, b = 0, a = 0;
                    for (int s = 0; s < 4; s++)         // four samples a pixel keep the edges smooth
                    {
                        uint c = at((ix + .25 + s % 2 * .5) / K, (iy + .25 + s / 2 * .5) / K - CatArt.Sky);
                        if (c == 0) continue;
                        r += (c >> 16 & 255) / 1020f; g += (c >> 8 & 255) / 1020f; b += (c & 255) / 1020f; a += .25f;
                    }
                    if (a > 0) Blend(ix, iy, r, g, b, a);
                }
        }

        // ---- pixels ----

        void Bounds(double x0, double y0, double x1, double y1, out int px0, out int py0, out int px1, out int py1)
        {
            px0 = Math.Max(0, (int)Math.Floor(x0 * K)); px1 = Math.Min(w - 1, (int)Math.Ceiling(x1 * K));
            py0 = Math.Max(0, (int)Math.Floor((y0 + CatArt.Sky) * K)); py1 = Math.Min(h - 1, (int)Math.Ceiling((y1 + CatArt.Sky) * K));
        }

        void Over(int x, int y, uint c, double alpha)
        {
            float a = (float)alpha, k = a / 255;
            Blend(x, y, (c >> 16 & 255) * k, (c >> 8 & 255) * k, (c & 255) * k, a);
        }

        void Blend(int x, int y, float r, float g, float b, float a)
        {
            int i = (y * w + x) * 4; float keep = 1 - a;
            px[i] = r + px[i] * keep; px[i + 1] = g + px[i + 1] * keep; px[i + 2] = b + px[i + 2] * keep; px[i + 3] = a + px[i + 3] * keep;
        }

        public void Mirror()
        {
            for (int y = 0; y < h; y++)
                for (int a = y * w * 4, b = a + (w - 1) * 4; a < b; a += 4, b -= 4)
                    for (int k = 0; k < 4; k++) { float t = px[a + k]; px[a + k] = px[b + k]; px[b + k] = t; }
        }

        /// <summary>The picture as ordinary ARGB pixels.</summary>
        public uint[] ToPixels()
        {
            var o = new uint[w * h];
            for (int i = 0; i < o.Length; i++)
            {
                float a = px[i * 4 + 3];
                uint alpha = (uint)(Math.Min(1, a) * 255 + .5f);
                if (alpha > 0) o[i] = alpha << 24 | Byte(px[i * 4] / a) << 16 | Byte(px[i * 4 + 1] / a) << 8 | Byte(px[i * 4 + 2] / a);
            }
            return o;
        }

        static uint Byte(float v) { return (uint)Math.Max(0, Math.Min(255, v * 255 + .5f)); }

        public static uint Mix(uint a, uint b, double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            uint r = (uint)((a >> 16 & 255) * (1 - t) + (b >> 16 & 255) * t), g = (uint)((a >> 8 & 255) * (1 - t) + (b >> 8 & 255) * t);
            return 0xFF000000 | r << 16 | g << 8 | (uint)((a & 255) * (1 - t) + (b & 255) * t);
        }
    }
}
