using System;

namespace TaskbarKitty
{
    /// <summary>One stretch of a furry shape: a line with a radius at each end.</summary>
    struct Bone
    {
        public readonly double X0, Y0, R0, X1, Y1, R1;
        public Bone(double x0, double y0, double r0, double x1, double y1, double r1)
        { X0 = x0; Y0 = y0; R0 = r0; X1 = x1; Y1 = y1; R1 = r1; }
        public static Bone Ball(double x, double y, double r) { return new Bone(x, y, r, x, y, r); }
    }

    /// <summary>A smooth, antialiased drawing surface measured in cat units, whatever the size on screen.</summary>
    sealed class Canvas
    {
        /// <summary>Pixels per cat unit.</summary>
        public readonly int K;
        /// <summary>How strongly single hairs catch the light.</summary>
        public double Gloss = .13;
        readonly int w, h;
        readonly float[] px;            // premultiplied r, g, b, a

        public Canvas(int k)
        {
            K = k; w = CatArt.W * k; h = CatArt.H * k;
            px = new float[w * h * 4];
        }

        public void Clear() { Array.Clear(px, 0, px.Length); }

        // ---- shapes ----

        /// <summary>A rounded, lit shape covered in fur. Bones melt into each other where they meet.</summary>
        /// <param name="colour">Colour of the coat at a point.</param>
        /// <param name="lie">Direction the hairs lie in, in degrees.</param>
        public void Fur(Bone[] bones, Func<double, double, uint> colour, double lie, double melt = 1.5, double shaggy = 0.35)
        {
            double x0 = 1e9, y0 = 1e9, x1 = -1e9, y1 = -1e9;
            foreach (var b in bones)
            {
                double r = Math.Max(b.R0, b.R1) + 1.5;
                x0 = Math.Min(x0, Math.Min(b.X0, b.X1) - r); x1 = Math.Max(x1, Math.Max(b.X0, b.X1) + r);
                y0 = Math.Min(y0, Math.Min(b.Y0, b.Y1) - r); y1 = Math.Max(y1, Math.Max(b.Y0, b.Y1) + r);
            }
            double ca = Math.Cos(lie * Math.PI / 180), sa = Math.Sin(lie * Math.PI / 180);
            double ox = bones[0].X0, oy = bones[0].Y0;      // hairs move along with the body
            var depth = new double[bones.Length]; var nxs = new double[bones.Length]; var nys = new double[bones.Length];

            Bounds(ref x0, ref y0, ref x1, ref y1, out int px0, out int py0, out int px1, out int py1);
            for (int iy = py0; iy <= py1; iy++)
                for (int ix = px0; ix <= px1; ix++)
                {
                    double x = (ix + .5) / K, y = (iy + .5) / K - CatArt.Sky, best = -1e9;
                    for (int i = 0; i < bones.Length; i++)
                    {
                        var b = bones[i];
                        double bx = b.X1 - b.X0, by = b.Y1 - b.Y0, len = bx * bx + by * by;
                        double u = len > 0 ? Math.Max(0, Math.Min(1, ((x - b.X0) * bx + (y - b.Y0) * by) / len)) : 0;
                        double dx = x - b.X0 - u * bx, dy = y - b.Y0 - u * by, r = b.R0 + u * (b.R1 - b.R0);
                        depth[i] = r - Math.Sqrt(dx * dx + dy * dy);
                        nxs[i] = dx / r; nys[i] = dy / r;
                        if (depth[i] > best) best = depth[i];
                    }
                    if (best < -1.4) continue;

                    double nx = 0, ny = 0, sum = 0;
                    for (int i = 0; i < bones.Length; i++)
                    {
                        double q = Math.Max(0, depth[i] - best + melt);
                        q *= q; nx += nxs[i] * q; ny += nys[i] * q; sum += q;
                    }
                    nx /= sum; ny /= sum;
                    best += (sum / (melt * melt) - 1) * melt * 0.2;

                    double along = (x - ox) * ca + (y - oy) * sa, across = (y - oy) * ca - (x - ox) * sa;
                    double hair = Noise(along * .7, across * 2.9) * .65 + Noise(along * 1.3 + 40, across * 5.5) * .35;
                    double cover = Step((best + hair * shaggy) * K + .5);
                    if (cover <= 0)
                    {
                        Darken(ix, iy, .22 * Math.Max(0, 1 + best / 1.4));      // soft contact shadow on what is behind
                        continue;
                    }

                    double n2 = Math.Min(.98, nx * nx + ny * ny), nz = Math.Sqrt(1 - n2);
                    double light = .70 + .36 * (-.30 * nx - .72 * ny + .62 * nz) + hair * Gloss;
                    light *= .74 + .26 * Math.Min(1, Math.Max(0, best) / 1.1);  // darker rim, readable on any wallpaper
                    Over(ix, iy, colour(x, y), cover, light);
                }
        }

        /// <summary>A flat ellipse. With onTop it only colours what is already there.</summary>
        public void Oval(double cx, double cy, double rx, double ry, uint c, double alpha = 1, double soft = 0, double tilt = 0, bool onTop = true)
        {
            double r = Math.Max(rx, ry) + soft + .5, x0 = cx - r, x1 = cx + r, y0 = cy - r, y1 = cy + r;
            double ca = Math.Cos(tilt * Math.PI / 180), sa = Math.Sin(tilt * Math.PI / 180), small = Math.Min(rx, ry);
            Bounds(ref x0, ref y0, ref x1, ref y1, out int px0, out int py0, out int px1, out int py1);
            for (int iy = py0; iy <= py1; iy++)
                for (int ix = px0; ix <= px1; ix++)
                {
                    double x = (ix + .5) / K - cx, y = (iy + .5) / K - CatArt.Sky - cy;
                    double a = (x * ca + y * sa) / rx, b = (y * ca - x * sa) / ry;
                    double d = (1 - Math.Sqrt(a * a + b * b)) * small;
                    double cover = soft > 0 ? Step(d / soft + .5) : Step(d * K + .5);
                    if (cover > 0) Over(ix, iy, c, cover * alpha, 1, onTop);
                }
        }

        /// <summary>A thin line, bent by <paramref name="sag"/> in the middle.</summary>
        public void Hair(double x0, double y0, double x1, double y1, double width, uint c, double alpha = 1, double sag = 0, bool onTop = false)
        {
            double r = width + 1, l = Math.Min(x0, x1) - r, m = Math.Max(x0, x1) + r;
            double t = Math.Min(y0, y1) - r - Math.Abs(sag), b = Math.Max(y0, y1) + r + Math.Abs(sag);
            double bx = x1 - x0, by = y1 - y0, len = Math.Max(1e-9, bx * bx + by * by);
            Bounds(ref l, ref t, ref m, ref b, out int px0, out int py0, out int px1, out int py1);
            for (int iy = py0; iy <= py1; iy++)
                for (int ix = px0; ix <= px1; ix++)
                {
                    double x = (ix + .5) / K, y = (iy + .5) / K - CatArt.Sky;
                    double u = Math.Max(0, Math.Min(1, ((x - x0) * bx + (y - y0) * by) / len));
                    double dx = x - x0 - u * bx, dy = y - y0 - u * by - sag * 4 * u * (1 - u);
                    double full = Math.Max(width, .5 / K), cover = Step((full - Math.Sqrt(dx * dx + dy * dy)) * K + .5);
                    if (cover > 0) Over(ix, iy, c, cover * alpha * Math.Min(1, width / full), 1, onTop);
                }
        }

        /// <summary>Colours every point the function returns a colour for.</summary>
        public void Paint(double x0, double y0, double x1, double y1, Func<double, double, uint> at)
        {
            Bounds(ref x0, ref y0, ref x1, ref y1, out int px0, out int py0, out int px1, out int py1);
            for (int iy = py0; iy <= py1; iy++)
                for (int ix = px0; ix <= px1; ix++)
                    for (int s = 0; s < 4; s++)         // four samples a pixel keep the edges smooth
                    {
                        uint c = at((ix + .25 + s % 2 * .5) / K, (iy + .25 + s / 2 * .5) / K - CatArt.Sky);
                        if (c != 0) Over(ix, iy, c, 1.0 / (4 - s), 1);
                    }
        }

        /// <summary>A point on a cubic curve given as x0, y0, x1, y1, x2, y2, x3, y3.</summary>
        public static void Curve(double[] c, double u, out double x, out double y)
        {
            double v = 1 - u, a = v * v * v, b = 3 * v * v * u, d = 3 * v * u * u, e = u * u * u;
            x = a * c[0] + b * c[2] + d * c[4] + e * c[6];
            y = a * c[1] + b * c[3] + d * c[5] + e * c[7];
        }

        // ---- pixels ----

        void Bounds(ref double x0, ref double y0, ref double x1, ref double y1, out int px0, out int py0, out int px1, out int py1)
        {
            px0 = Math.Max(0, (int)Math.Floor(x0 * K)); px1 = Math.Min(w - 1, (int)Math.Ceiling(x1 * K));
            py0 = Math.Max(0, (int)Math.Floor((y0 + CatArt.Sky) * K)); py1 = Math.Min(h - 1, (int)Math.Ceiling((y1 + CatArt.Sky) * K));
        }

        static double Step(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

        void Darken(int x, int y, double much)
        {
            int i = (y * w + x) * 4; float k = (float)(1 - much);
            px[i] *= k; px[i + 1] *= k; px[i + 2] *= k;
        }

        void Over(int x, int y, uint c, double alpha, double light, bool onTop = false)
        {
            float a = (float)alpha, k = (float)(light * alpha / 255);
            float r = Math.Min(a, (c >> 16 & 255) * k), g = Math.Min(a, (c >> 8 & 255) * k), b = Math.Min(a, (c & 255) * k);
            if (onTop)
            {
                int i = (y * w + x) * 4; float under = px[i + 3], keep = 1 - a;
                px[i] = r * under + px[i] * keep; px[i + 1] = g * under + px[i + 1] * keep; px[i + 2] = b * under + px[i + 2] * keep;
            }
            else Blend(x, y, r, g, b, a);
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

        /// <summary>The picture as ordinary ARGB pixels, at <paramref name="scale"/> pixels per cat unit.</summary>
        public uint[] ToPixels(int scale)
        {
            int n = K / scale, ow = w / n, oh = h / n;
            var o = new uint[ow * oh];
            for (int y = 0; y < oh; y++)
                for (int x = 0; x < ow; x++)
                {
                    float r = 0, g = 0, b = 0, a = 0;
                    for (int j = 0; j < n; j++)
                        for (int i = 0; i < n; i++)
                        {
                            int p = ((y * n + j) * w + x * n + i) * 4;
                            r += px[p]; g += px[p + 1]; b += px[p + 2]; a += px[p + 3];
                        }
                    uint alpha = (uint)(a / (n * n) * 255 + .5f);
                    if (alpha > 0) o[y * ow + x] = alpha << 24 | Byte(r / a) << 16 | Byte(g / a) << 8 | Byte(b / a);
                }
            return o;
        }

        static uint Byte(float v) { return (uint)Math.Max(0, Math.Min(255, v * 255 + .5f)); }

        // ---- colour helpers ----

        public static uint Mix(uint a, uint b, double t)
        {
            t = Step(t);
            uint r = (uint)((a >> 16 & 255) * (1 - t) + (b >> 16 & 255) * t), g = (uint)((a >> 8 & 255) * (1 - t) + (b >> 8 & 255) * t);
            return 0xFF000000 | r << 16 | g << 8 | (uint)((a & 255) * (1 - t) + (b & 255) * t);
        }

        /// <summary>Smooth random values from -1 to 1.</summary>
        public static double Noise(double x, double y)
        {
            double fx = Math.Floor(x), fy = Math.Floor(y), u = x - fx, v = y - fy;
            int ix = (int)fx, iy = (int)fy;
            u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
            return (Hash(ix, iy) * (1 - u) + Hash(ix + 1, iy) * u) * (1 - v) + (Hash(ix, iy + 1) * (1 - u) + Hash(ix + 1, iy + 1) * u) * v;
        }

        static double Hash(int x, int y)
        {
            unchecked
            {
                uint n = (uint)(x * 374761393 + y * 668265263);
                n = (n ^ n >> 13) * 1274126177; n ^= n >> 16;
                return (n & 0xFFFF) / 32767.5 - 1;
            }
        }
    }
}
