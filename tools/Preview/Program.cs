// Checks the cat's behaviour, then draws every pose to a PNG and rebuilds the app icon. Runs on any OS.
// Usage: dotnet run --project tools/Preview -- <output folder> [icon path]
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using TaskbarKitty;

const int S = 3, W = CatArt.W * S, H = CatArt.H * S;      // S: screen pixels per cat unit in the pictures
string outDir = args.Length > 0 ? args[0] : "preview";
Directory.CreateDirectory(outDir);
var art = new CatArt();
void Check(bool ok, string what) { if (!ok) { Console.Error.WriteLine("FAIL: " + what); Environment.Exit(1); } Console.WriteLine("ok: " + what); }

// --- art: her paws must reach the last pixel row, which sits on the taskbar's top edge
foreach (var coat in Coat.All)
    foreach (var pose in new[] { Pose.Sit, Pose.Walk, Pose.Sleep, Pose.Groom, Pose.Happy })
        for (double t = 0; t < 5; t += 0.05)
            if (!art.Render(pose, t, false, 0, 0, coat, true, S).Skip((H - 1) * W).Any(p => p >> 24 > 100))
                Check(false, $"{coat.Name} {pose} floats at t={t:0.00}");
Check(true, "every grounded pose touches the taskbar in every frame");

// --- behaviour: an hour or so of cat life
var brain = new CatBrain(new Random(7)) { X = 300 };
var seen = new HashSet<Pose>();
for (int i = 0; i < 200000; i++)
{
    brain.Update(1 / 30.0, 1032, 0, 1816, 2);
    seen.Add(brain.Pose);
    if (brain.Feet != 1032 || brain.X < 0 || brain.X > 1816) Check(false, "left the taskbar");
}
Check(true, "stays on the taskbar");
Check(seen.SetEquals(new[] { Pose.Sit, Pose.Walk, Pose.Sleep, Pose.Groom }), "sits, walks, sleeps and grooms by herself");
brain.PickUp(); brain.Feet = 200; brain.X = 900;
brain.Update(1, 1032, 0, 1816, 2);
Check(brain.Feet == 200 && brain.Pose == Pose.Held, "stays in your hand while held");
brain.Drop(99999, -99999, 2);
bool chute = false; double fastest = 0;
for (int i = 0; i < 900 && brain.Pose is Pose.Fall or Pose.Parachute; i++)
{
    double before = brain.Feet;
    brain.Update(1 / 30.0, 1032, 0, 1816, 2);
    if (brain.Pose != Pose.Parachute) continue;
    if (!chute) { chute = true; brain.Pet(); Check(brain.Pose == Pose.Parachute, "a click in mid-air doesn't teleport her down"); }
    fastest = brain.Feet - before;
}
Check(chute && fastest < 6, "floats down gently on her parachute");
Check(brain.Feet == 1032 && brain.Pose != Pose.Fall && brain.X <= 1816, "lands on the taskbar when thrown");
brain.PickUp(); brain.Feet = 1000; brain.Drop(0, 0, 2);
for (int i = 0; i < 30; i++) { brain.Update(1 / 30.0, 1032, 0, 1816, 2); if (brain.Pose == Pose.Parachute) Check(false, "no parachute for a tiny hop"); }
Check(brain.Feet == 1032, "a tiny hop needs no parachute");
brain.Pet();
Check(brain.Pose == Pose.Happy, "likes being petted");
brain.Update(1 / 30.0, 1078, 0, 1816, 2);
Check(brain.Feet == 1078, "follows an auto-hiding taskbar");

// --- contact sheet
var cells = new List<uint[]>();
foreach (var coat in Coat.All)
    foreach (var (pose, t, left, hat) in new[] {
        (Pose.Sit, 1.0, false, false), (Pose.Walk, 0.15, false, false), (Pose.Walk, 0.5, true, false), (Pose.Sleep, 1.0, false, false),
        (Pose.Groom, 0.2, false, false), (Pose.Happy, 0.6, false, false), (Pose.Held, 0.3, false, false), (Pose.Parachute, 0.05, false, false), (Pose.Parachute, 1.0, false, true), (Pose.Sit, 0.5, false, true), (Pose.Sleep, 1.0, true, true) })
        cells.Add(art.Render(pose, t, left, 0, 0, coat, hat, S));
int cols = 11, rows = Coat.All.Length, bar = 12;
int sw = cols * W, sh = rows * (H + bar);
var sheet = new uint[sw * sh];
for (int y = 0; y < sh; y++)
    for (int x = 0; x < sw; x++)
    {
        int cy = y % (H + bar);
        sheet[y * sw + x] = cy < H ? OnTop(cells[y / (H + bar) * cols + x / W][cy * W + x % W], 0xFF7FB2E0) : 0xFF202634;
    }
File.WriteAllBytes(Path.Combine(outDir, "poses.png"), Png(sheet, sw, sh));

// --- icon: her head, cropped square
if (args.Length > 1)
{
    var pngs = new[] { 1, 2, 8 }.Select(k =>
    {
        const int crop = 24, left = 17, top = 3;        // cat units; 24 * 4 / 3 = 32
        int n = 32 * k, big = Math.Max(4, 4 * k); var o = new uint[n * n];
        var img = art.Render(Pose.Sit, 1, false, 0, 0, Coat.All[0], false, big);
        int step = crop * big / n;                      // 3 pixels drawn for each icon pixel
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            double a = 0, r = 0, g = 0, b = 0;
            for (int j = 0; j < step * step; j++)
            {
                uint p = img[((top + CatArt.Sky) * big + y * step + j / step) * CatArt.W * big + left * big + x * step + j % step];
                double q = p >> 24; a += q; r += q * (p >> 16 & 255); g += q * (p >> 8 & 255); b += q * (p & 255);
            }
            if (a > 0) o[y * n + x] = (uint)(a / step / step) << 24 | (uint)(r / a) << 16 | (uint)(g / a) << 8 | (uint)(b / a);
        }
        return (n, data: Png(o, n, n));
    }).ToArray();
    using var w = new BinaryWriter(File.Create(args[1]));
    w.Write((short)0); w.Write((short)1); w.Write((short)pngs.Length);
    int off = 6 + 16 * pngs.Length;
    foreach (var (n, data) in pngs)
    {
        w.Write((byte)n); w.Write((byte)n); w.Write((short)0); w.Write((short)1); w.Write((short)32);
        w.Write(data.Length); w.Write(off); off += data.Length;
    }
    foreach (var (_, data) in pngs) w.Write(data);
}

static uint OnTop(uint c, uint under)
{
    uint a = c >> 24, o = 0xFF000000;
    for (int s = 0; s < 24; s += 8) o |= ((c >> s & 255) * a + (under >> s & 255) * (255 - a)) / 255 << s;
    return o;
}

static byte[] Png(uint[] argb, int w, int h)
{
    var raw = new MemoryStream();
    using (var z = new ZLibStream(raw, CompressionLevel.Optimal, true))
        for (int y = 0; y < h; y++)
        {
            z.WriteByte(0);
            for (int x = 0; x < w; x++)
            {
                uint c = argb[y * w + x];
                z.WriteByte((byte)(c >> 16)); z.WriteByte((byte)(c >> 8)); z.WriteByte((byte)c); z.WriteByte((byte)(c >> 24));
            }
        }
    var ms = new MemoryStream();
    ms.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
    var head = new byte[13];
    BinaryPrimitives.WriteInt32BigEndian(head, w); BinaryPrimitives.WriteInt32BigEndian(head.AsSpan(4), h);
    head[8] = 8; head[9] = 6;
    foreach (var (type, d) in new[] { ("IHDR", head), ("IDAT", raw.ToArray()), ("IEND", Array.Empty<byte>()) })
    {
        var body = Encoding.ASCII.GetBytes(type).Concat(d).ToArray();
        uint crc = 0xFFFFFFFF;
        foreach (byte b in body) { crc ^= b; for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? crc >> 1 ^ 0xEDB88320 : crc >> 1; }
        var n = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(n, d.Length); ms.Write(n);
        ms.Write(body);
        BinaryPrimitives.WriteUInt32BigEndian(n, ~crc); ms.Write(n);
    }
    return ms.ToArray();
}
