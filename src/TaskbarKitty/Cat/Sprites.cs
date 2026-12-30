using System;
using System.Collections.Generic;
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
        /// <summary>On the sheet every cat shares, not on her own.</summary>
        public readonly bool Shared;
        /// <summary>What the red cloth on it becomes, as red, green and blue in full light, or null to leave it red.</summary>
        public readonly float[] Cloth;
        public Part(int x, int y, int w, int h, bool shared = false, float[] cloth = null) { X = x; Y = y; W = w; H = h; Shared = shared; Cloth = cloth; }
        public Part In(float[] cloth) { return new Part(X, Y, W, H, Shared, cloth); }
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

        // from props.png, which tools/art/props.py draws
        public static readonly Part
            Witch = new Part(0, 0, 150, 128, true),
            Party = new Part(152, 0, 96, 128, true),
            Biscuit = new Part(250, 0, 64, 40, true),
            BedBack = new Part(0, 130, 392, 84, true),
            BedFront = new Part(0, 216, 392, 76, true),
            Yawning = new Part(0, 294, 40, 44, true),
            Tongue = new Part(42, 294, 24, 26, true),
            MeowRight = new Part(0, 342, 226, 134, true),
            MeowLeft = new Part(230, 342, 226, 134, true),
            BoxBack = new Part(0, 480, 340, 96, true),
            BoxFront = new Part(0, 578, 340, 104, true),
            Mouse = new Part(342, 480, 96, 52, true),
            Keyboard = new Part(342, 534, 116, 24, true),
            Scarf = new Part(0, 684, 140, 104, true),
            Bow = new Part(150, 684, 104, 64, true),
            Crown = new Part(260, 684, 100, 72, true),
            GoldenFish = new Part(0, 792, 64, 40, true),
            Wreath = new Part(0, 1042, 124, 56, true),
            Cap = new Part(150, 1042, 150, 90, true);
        /// <summary>In the order of the <see cref="Collection"/>.</summary>
        public static readonly Part[] Finds = Enumerable.Range(0, 24).Select(i => new Part(66 + i % 6 * 62, 792 + i / 6 * 62, 60, 60, true)).ToArray();

        // red, blue, green, purple, golden
        static readonly float[][] cloths = { null, new[] { .36f, .56f, .84f }, new[] { .42f, .68f, .42f }, new[] { .62f, .46f, .80f }, new[] { .96f, .76f, .30f } };
        /// <summary>The two halves of the bed, by the colour of the cushion.</summary>
        public static readonly Part[] BedBacks = cloths.Select(BedBack.In).ToArray(), BedFronts = cloths.Select(BedFront.In).ToArray();

        static Sprites props;
        public static Sprites Props
        {
            get
            {
                if (props == null)
                    using (var s = typeof(Sprites).Assembly.GetManifestResourceStream("props.png")) props = new Sprites(s, false);
                return props;
            }
        }

        sealed class Source
        {
            public string Name;
            public Func<Stream> Open;
            public Sprites Sheet;           // only read once somebody wears it: each takes 13 MB
            public float[] Coat;            // the tabby, dyed: its darkest, middle and lightest hair
        }

        const string Extra = "cats.";
        const int SheetW = 760, SheetH = 1106, Largest = 4;      // a sheet can be this many times larger, and is made to fit

        static List<Source> BuiltIn()
        {
            var own = typeof(Sprites).Assembly;
            var all = new List<Source> { new Source { Name = "Loewie", Open = OpenTabby } };
            void Dye(string name, params float[] coat) { all.Add(new Source { Name = name, Open = OpenTabby, Coat = coat }); }
            Dye("Ginger", 66, 24, 8, 204, 118, 48, 255, 226, 178);
            Dye("Grey", 24, 26, 32, 104, 110, 122, 214, 219, 226);
            Dye("Black", 8, 8, 11, 46, 46, 54, 138, 138, 150);
            Dye("Cream", 92, 66, 48, 222, 198, 168, 255, 248, 236);
            foreach (string r in own.GetManifestResourceNames().Where(n => n.StartsWith(Extra, StringComparison.Ordinal)).OrderBy(n => n))
                all.Add(new Source { Name = Path.GetFileNameWithoutExtension(r.Substring(Extra.Length)), Open = () => own.GetManifestResourceStream(r) });
            return all;
        }

        static List<Source> sources = BuiltIn();
        /// <summary>The cats everybody has. The ones after these are somebody's own.</summary>
        public static readonly string[] Everybodys = Names();
        static string seen;                 // the folder as it was last time

        public static Stream OpenTabby() { return typeof(Sprites).Assembly.GetManifestResourceStream("tabby.png"); }

        public static string[] Names() { return sources.Select(s => s.Name).ToArray(); }

        /// <summary>Adds the sheets found in a folder to the built-in cats.</summary>
        /// <returns>Null when nothing changed since last time, else what was wrong with the ones left out.</returns>
        public static string[] Find(string folder)
        {
            var files = Directory.Exists(folder) ? new DirectoryInfo(folder).GetFiles("*.png").OrderBy(f => f.Name).ToArray() : new FileInfo[0];
            string now = string.Join("|", files.Select(f => f.Name + f.Length + "," + f.LastWriteTimeUtc.Ticks));
            if (now == seen) return null;
            seen = now;

            var found = BuiltIn();
            found[0].Sheet = sources[0].Sheet;
            var wrong = new List<string>();
            foreach (var f in files)
            {
                string name = Path.GetFileNameWithoutExtension(f.Name), path = f.FullName;
                int coat = found.FindIndex(s => s.Coat != null && string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
                if (coat < 0 && found.Any(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase))) { wrong.Add(name + ": there is already a cat with that name"); continue; }
                try
                {
                    using (var s = File.OpenRead(path)) new Sprites(s);
                    var own = new Source { Name = name, Open = () => File.OpenRead(path) };
                    if (coat < 0) found.Add(own); else found[coat] = own;               // your own Ginger was there before ours
                }
                // Somebody's own file can be broken in any way at all. That must cost her a coat, not her life.
                catch (Exception e) { wrong.Add(name + ": " + (e is InvalidDataException || e is IOException ? e.Message : "this is not a picture I can read")); }
            }
            sources = found;
            return wrong.ToArray();
        }

        /// <summary>The sheet of one of the cats. One that is gone or has been broken since means the tabby.</summary>
        public static Sprites Of(int cat)
        {
            var source = sources[cat < 0 || cat >= sources.Count ? 0 : cat];
            if (source.Sheet != null) return source.Sheet;
            try { using (var s = source.Open()) return source.Sheet = new Sprites(s, true, source.Coat); }
            catch (Exception) when (source != sources[0]) { return source.Sheet = Of(0); }
        }

        readonly int w, h;
        readonly float[] px;            // premultiplied r, g, b, a

        Sprites(Stream png, bool cat = true, float[] coat = null)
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
                    if (f[at + 16] != 8 || f[at + 17] != 6 || f[at + 20] != 0) throw new InvalidDataException("the picture must be a plain 8-bit RGBA PNG");
                    if (cat && (w <= 0 || h <= 0 || Math.Abs((double)w * SheetH / ((double)h * SheetW) - 1) > .02)) throw new InvalidDataException("the picture is " + w + " by " + h + " pixels, which is another shape than Loewie.png. Make it " + SheetW + " by " + SheetH + ", or another size with the same shape");
                    if (cat && w > SheetW * Largest) throw new InvalidDataException("the picture is too large. It can be up to " + SheetW * Largest + " by " + SheetH * Largest + " pixels");
                }
                else if (type == "IDAT") packed.Write(f, at + 8, len);
                at += len + 12;
            }

            if (w == 0) throw new InvalidDataException("this is not a PNG");
            packed.Position = 2;        // skip the zlib header
            var raw = new MemoryStream();
            using (var z = new DeflateStream(packed, CompressionMode.Decompress)) z.CopyTo(raw);
            byte[] d = raw.ToArray();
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
            }
            if (cat && (w != SheetW || h != SheetH)) { px = Fit(d, w, h); w = SheetW; h = SheetH; return; }

            px = new float[w * h * 4];
            for (int y = 0; y < h; y++)
            {
                int start = y * (row + 1) + 1;
                for (int x = 0; x < w; x++)
                {
                    int s = start + x * 4, o = (y * w + x) * 4;
                    float a = d[s + 3] / 255f;
                    float r = d[s] / 255f, g = d[s + 1] / 255f, b = d[s + 2] / 255f;
                    if (coat != null && (y < 820 || y >= Lids.Y && x >= Lids.X && x < Lids.X + Lids.W))
                    {
                        // as light as it was, in other colours
                        float light = Math.Max(0, Math.Min(1, (.3f * r + .59f * g + .11f * b - .08f) / .72f)) * 2;
                        int from = light < 1 ? 0 : 3; if (light >= 1) light--;
                        r = (coat[from] + (coat[from + 3] - coat[from]) * light) / 255; g = (coat[from + 1] + (coat[from + 4] - coat[from + 1]) * light) / 255; b = (coat[from + 2] + (coat[from + 5] - coat[from + 2]) * light) / 255;
                    }
                    px[o] = r * a; px[o + 1] = g * a; px[o + 2] = b * a; px[o + 3] = a;
                }
            }
        }

        /// <summary>A sheet of another size, made to fit: every pixel is the average of what it covers.</summary>
        /// <param name="d">Rows of r, g, b, a, each with a byte in front.</param>
        static float[] Fit(byte[] d, int w, int h)
        {
            var to = new float[SheetW * SheetH * 4];
            double across = (double)w / SheetW, down = (double)h / SheetH;
            for (int y = 0; y < SheetH; y++)
                for (int x = 0; x < SheetW; x++)
                {
                    double left = x * across, right = Math.Min(w, left + across), top = y * down, bottom = Math.Min(h, top + down);
                    double r = 0, g = 0, b = 0, a = 0;
                    for (int j = (int)top; j < bottom; j++)
                        for (int i = (int)left; i < right; i++)
                        {
                            int s = j * (w * 4 + 1) + 1 + i * 4;
                            double part = (Math.Min(right, i + 1) - Math.Max(left, i)) * (Math.Min(bottom, j + 1) - Math.Max(top, j)) * d[s + 3];
                            r += d[s] * part; g += d[s + 1] * part; b += d[s + 2] * part; a += part;
                        }
                    double all = across * down * 255;
                    int o = (y * SheetW + x) * 4;
                    to[o] = (float)(r / all / 255); to[o + 1] = (float)(g / all / 255); to[o + 2] = (float)(b / all / 255); to[o + 3] = (float)(a / all);
                }
            return to;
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
                    float red = px[o], green = px[o + 1], blue = px[o + 2];
                    // The cloth is as green as it is blue, and the wicker isn't.
                    if (p.Cloth != null && red > 1.8f * green && green < 1.3f * blue) { float light = red / .83f; red = Math.Min(1, light * p.Cloth[0]); green = Math.Min(1, light * p.Cloth[1]); blue = Math.Min(1, light * p.Cloth[2]); }
                    r += red * k; g += green * k; b += blue * k; a += px[o + 3] * k;
                }
        }
    }
}
