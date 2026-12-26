using System;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace TaskbarKitty
{
    /// <summary>One drawing on the sprite sheet, in sheet pixels.</summary>
    sealed class Part
    {
        /// <summary>Sheet pixels per cat unit.</summary>
        public const double Density = 8.4;
        public readonly int X, Y, W, H;
        public Part(int x, int y, int w, int h) { X = x; Y = y; W = w; H = h; }
    }

    /// <summary>The sprite sheet. Reads an 8-bit RGBA PNG without any Windows code, so she can be previewed anywhere.</summary>
    sealed class Sprites
    {
        public static readonly Part
            Sitting = new Part(0, 0, 232, 332),
            Petted = new Part(234, 0, 212, 300),
            Washing = new Part(448, 0, 253, 276),
            Stretched = new Part(0, 334, 424, 265),
            Loaf = new Part(426, 334, 257, 229),
            Walking = new Part(0, 601, 420, 219),
            Curled = new Part(422, 601, 308, 215),
            CurledHat = new Part(0, 822, 349, 198),
            Santa = new Part(351, 822, 142, 114),
            Straw = new Part(495, 822, 150, 84),
            Pumpkin = new Part(0, 1022, 120, 84),
            Lids = new Part(122, 1022, 85, 30);

        const string Extra = "cats.";
        static readonly string[] resources = new[] { "tabby.png" }
            .Concat(typeof(Sprites).Assembly.GetManifestResourceNames().Where(n => n.StartsWith(Extra, StringComparison.Ordinal)).OrderBy(n => n))
            .ToArray();
        static readonly Sprites[] loaded = new Sprites[resources.Length];

        public static string[] Names()
        {
            return resources.Select((r, i) => i == 0 ? "Tabby" : Path.GetFileNameWithoutExtension(r.Substring(Extra.Length))).ToArray();
        }

        /// <summary>The sheet of one of the cats. A number that no longer exists means the tabby.</summary>
        public static Sprites Of(int cat)
        {
            if (cat < 0 || cat >= loaded.Length) cat = 0;
            if (loaded[cat] == null)
                using (var s = typeof(Sprites).Assembly.GetManifestResourceStream(resources[cat])) loaded[cat] = new Sprites(s);
            return loaded[cat];
        }

        readonly int w, h;
        readonly float[] px;            // premultiplied r, g, b, a

        Sprites(Stream png)
        {
            var file = new MemoryStream();
            png.CopyTo(file);
            byte[] f = file.ToArray();
            var packed = new MemoryStream();
            for (int at = 8; at < f.Length;)
            {
                int len = Int(f, at);
                string type = System.Text.Encoding.ASCII.GetString(f, at + 4, 4);
                if (type == "IHDR")
                {
                    w = Int(f, at + 8); h = Int(f, at + 12);
                    if (f[at + 16] != 8 || f[at + 17] != 6 || f[at + 20] != 0) throw new InvalidDataException("The sprite sheet must be a plain 8-bit RGBA PNG");
                }
                else if (type == "IDAT") packed.Write(f, at + 8, len);
                at += len + 12;
            }

            packed.Position = 2;        // skip the zlib header
            var raw = new MemoryStream();
            using (var z = new DeflateStream(packed, CompressionMode.Decompress)) z.CopyTo(raw);
            byte[] d = raw.ToArray();
            px = new float[w * h * 4];
            int row = w * 4;
            for (int y = 0; y < h; y++)
            {
                int start = y * (row + 1) + 1, filter = d[start - 1];
                for (int i = 0; i < row; i++)
                {
                    int left = i >= 4 ? d[start + i - 4] : 0, up = y > 0 ? d[start + i - row - 1] : 0, corner = i >= 4 && y > 0 ? d[start + i - row - 5] : 0;
                    int guess = filter == 1 ? left : filter == 2 ? up : filter == 3 ? (left + up) / 2 : filter == 4 ? Paeth(left, up, corner) : 0;
                    d[start + i] = (byte)(d[start + i] + guess);
                }
                for (int x = 0; x < w; x++)
                {
                    int s = start + x * 4, o = (y * w + x) * 4;
                    float a = d[s + 3] / 255f;
                    px[o] = d[s] / 255f * a; px[o + 1] = d[s + 1] / 255f * a; px[o + 2] = d[s + 2] / 255f * a; px[o + 3] = a;
                }
            }
        }

        static int Int(byte[] b, int i) { return b[i] << 24 | b[i + 1] << 16 | b[i + 2] << 8 | b[i + 3]; }

        static int Paeth(int a, int b, int c)
        {
            int pa = Math.Abs(b - c), pb = Math.Abs(a - c), pc = Math.Abs(a + b - 2 * c);
            return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
        }

        /// <summary>Adds the smoothed colour at a point inside a drawing. Outside it there is nothing.</summary>
        public void Sample(Part p, double x, double y, ref float r, ref float g, ref float b, ref float a)
        {
            x -= .5; y -= .5;
            if (x <= -1 || y <= -1 || x >= p.W || y >= p.H) return;
            int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
            float u = (float)(x - x0), v = (float)(y - y0);
            for (int j = 0; j < 2; j++)
                for (int i = 0; i < 2; i++)
                {
                    int sx = x0 + i, sy = y0 + j;
                    if (sx < 0 || sy < 0 || sx >= p.W || sy >= p.H) continue;
                    float k = (i == 0 ? 1 - u : u) * (j == 0 ? 1 - v : v);
                    int o = ((p.Y + sy) * w + p.X + sx) * 4;
                    r += px[o] * k; g += px[o + 1] * k; b += px[o + 2] * k; a += px[o + 3] * k;
                }
        }
    }
}
