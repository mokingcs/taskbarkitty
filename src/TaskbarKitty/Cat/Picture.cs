using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace TaskbarKitty
{
    /// <summary>Makes a PNG of what CatArt drew.</summary>
    static class Picture
    {
        /// <summary>For an img in her window. Empty when there is nothing on it.</summary>
        public static string Url(uint[] px, int scale) { var png = Cut(px, scale); return png.Length == 0 ? "" : "data:image/png;base64," + Convert.ToBase64String(png); }

        /// <summary>Cuts the empty edges off one of her pictures, and makes a PNG of the rest.</summary>
        public static byte[] Cut(uint[] px, int scale)
        {
            int w = CatArt.W * scale, h = px.Length / w, x0 = w, x1 = 0, y0 = h, y1 = 0;
            for (int i = 0; i < px.Length; i++)
                if (px[i] >> 24 > 8) { int x = i % w, y = i / w; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
            if (x1 < x0) return new byte[0];
            int wide = x1 - x0 + 1, high = y1 - y0 + 1;
            var cut = new uint[wide * high];
            for (int y = 0; y < high; y++) Array.Copy(px, (y + y0) * w + x0, cut, y * wide, wide);
            return Png(cut, wide, high);
        }

        static byte[] Png(uint[] argb, int w, int h)
        {
            var raw = new byte[h * (w * 4 + 1)];
            for (int y = 0, o = 0; y < h; y++)
            {
                o++;                                                    // no filter
                for (int x = 0; x < w; x++) { uint c = argb[y * w + x]; raw[o++] = (byte)(c >> 16); raw[o++] = (byte)(c >> 8); raw[o++] = (byte)c; raw[o++] = (byte)(c >> 24); }
            }
            uint a = 1, b = 0;
            foreach (byte v in raw) { a = (a + v) % 65521; b = (b + a) % 65521; }
            var data = new MemoryStream();
            data.WriteByte(0x78); data.WriteByte(0x9C);
            using (var z = new DeflateStream(data, CompressionMode.Compress, true)) z.Write(raw, 0, raw.Length);
            data.Write(Big(b << 16 | a), 0, 4);

            var png = new MemoryStream();
            png.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
            Chunk(png, "IHDR", Big((uint)w).Concat(Big((uint)h)).Concat(new byte[] { 8, 6, 0, 0, 0 }).ToArray());
            Chunk(png, "IDAT", data.ToArray());
            Chunk(png, "IEND", new byte[0]);
            return png.ToArray();
        }

        static byte[] Big(uint n) { return new[] { (byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n }; }

        static void Chunk(Stream to, string type, byte[] data)
        {
            var body = Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
            uint crc = 0xFFFFFFFF;
            foreach (byte v in body) { crc ^= v; for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? crc >> 1 ^ 0xEDB88320 : crc >> 1; }
            to.Write(Big((uint)data.Length), 0, 4); to.Write(body, 0, body.Length); to.Write(Big(~crc), 0, 4);
        }
    }
}
