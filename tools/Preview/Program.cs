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
var hats = new[] { Hat.None, Hat.Winter, Hat.Summer, Hat.Autumn, Hat.Witch, Hat.Party };
foreach (var hat in hats)
    foreach (var pose in new[] { Pose.Sit, Pose.Walk, Pose.Sleep, Pose.Groom, Pose.Happy })
        for (double t = 0; t < (pose == Pose.Sleep ? 50 : 5); t += pose == Pose.Sleep ? 0.5 : 0.05)
            if (!art.Render(pose, t, false, hat, S).Skip((H - 1) * W).Any(p => p >> 24 > 100))
                Check(false, $"{hat} {pose} floats at t={t:0.00}");
Check(true, "every grounded pose touches the taskbar in every frame");

// --- behaviour: an hour or so of cat life
const int Half = CatArt.W; // the middle of the cat at scale 2
List<Ledge> Floor(int y) => new() { new Ledge(-1, 0, 1816 + 2 * Half, y) };
var brain = new CatBrain(new Random(7)) { X = 300, Feet = 1032 };
var seen = new HashSet<Pose>();
int asleep8 = 0, hours8 = 8 * 3600 * 30;
for (int i = 0; i < hours8; i++)
{
    brain.Update(1 / 30.0, Floor(1032), 2);
    seen.Add(brain.Pose);
    if (brain.Pose == Pose.Sleep) asleep8++;
    if (brain.Feet != 1032 || brain.X < 0 || brain.X > 1816) Check(false, "left the taskbar");
}
Check(true, "stays on the taskbar");
Check(asleep8 > hours8 / 5 && asleep8 < hours8 * 2 / 5, $"naps, but not all day ({100 * asleep8 / hours8}% of eight hours)");
Check(seen.SetEquals(new[] { Pose.Sit, Pose.Walk, Pose.Sleep, Pose.Groom, Pose.Meow, Pose.Stretch }), "sits, walks, sleeps, grooms, meows and stretches by herself");
brain.PickUp(); brain.Feet = 200; brain.X = 900;
brain.Update(1, Floor(1032), 2);
Check(brain.Feet == 200 && brain.Pose == Pose.Held, "stays in your hand while held");
brain.Drop(99999, -99999, 2);
bool chute = false; double fastest = 0;
for (int i = 0; i < 900 && brain.Pose is Pose.Fall or Pose.Parachute; i++)
{
    double before = brain.Feet;
    brain.Update(1 / 30.0, Floor(1032), 2);
    if (brain.Pose != Pose.Parachute) continue;
    if (!chute) { chute = true; brain.Pet(); Check(brain.Pose == Pose.Parachute, "a click in mid-air doesn't teleport her down"); }
    fastest = brain.Feet - before;
}
Check(chute && fastest < 6, "floats down gently on her parachute");
Check(brain.Feet == 1032 && brain.Pose != Pose.Fall && brain.X <= 1816, "lands on the taskbar when thrown");
brain.PickUp(); brain.Feet = 1000; brain.Drop(0, 0, 2);
for (int i = 0; i < 30; i++) { brain.Update(1 / 30.0, Floor(1032), 2); if (brain.Pose == Pose.Parachute) Check(false, "no parachute for a tiny hop"); }
Check(brain.Feet == 1032, "a tiny hop needs no parachute");
brain.Pet();
Check(brain.Pose == Pose.Happy, "likes being petted");
brain.Update(1 / 30.0, Floor(1078), 2);
Check(brain.Feet == 1078, "follows an auto-hiding taskbar");

foreach (var (longNap, seconds) in new[] { (false, 30), (true, 600) })
{
    brain.Nap(longNap, 2);
    for (int i = 0; i < seconds - 1; i++) brain.Update(1, Floor(1078), 2);
    bool asleep = brain.Pose == Pose.Sleep;
    brain.Update(2, Floor(1078), 2);
    Check(asleep && brain.Pose == (longNap ? Pose.Stretch : Pose.Sit), $"a {(longNap ? "long" : "short")} nap lasts {seconds} seconds");
}

// --- windows and screens
Box window = new() { Id = 5, Left = 400, Top = 700, Right = 1000, Bottom = 900 };
Box cover = new() { Id = 6, Left = 600, Top = 600, Right = 800, Bottom = 800 };
var screens = new[] { new Monitor { Left = 0, Top = 0, Right = 1920, Floor = 1032, CatHeight = 80 } };
var tops = Ledges.Build(screens, new[] { cover, window }).Where(l => l.Id == 5).ToList();
Check(tops.Count == 2 && tops[0].Right == 600 && tops[1].Left == 800, "a window in front covers part of the one behind");
Check(Ledges.Build(screens, new[] { new Box { Id = 7, Right = 1920, Bottom = 1032 } }).Count == 1, "no sitting above a maximised window");

CatBrain Dropped(List<Ledge> on, double x, double feet)
{
    var cat = new CatBrain(new Random(1)) { X = x - Half };
    cat.Feet = feet; cat.PickUp(); cat.Drop(0, 0, 2);
    for (int i = 0; i < 300; i++) cat.Update(1 / 30.0, on, 2);
    return cat;
}
var desk = Ledges.Build(screens, new[] { window });
var sitter = Dropped(desk, 500, 600);
Check(sitter.Feet == 700, "lands on top of a window");
window.Left += 300; window.Right += 300; window.Top -= 50;
double was = sitter.X;
sitter.Update(1 / 30.0, Ledges.Build(screens, new[] { window }), 2);
Check(sitter.Feet == 650 && sitter.X == was + 300, "rides along when the window moves");
sitter.Update(1 / 30.0, Floor(1032), 2);
for (int i = 0; i < 600; i++) sitter.Update(1 / 30.0, Floor(1032), 2);
Check(sitter.Feet == 1032, "falls to the taskbar when the window closes");

// Another window comes in front of the one she is on: first only for a moment, then for good.
Box front = new() { Id = 8, Left = 300, Top = 600, Right = 1100, Bottom = 950 }, hers = new() { Id = 5, Left = 400, Top = 700, Right = 1000, Bottom = 900 };
CatBrain Behind(double seconds, out HashSet<Pose> poses, params Box[] now)
{
    var cat = Dropped(desk, 700, 600);
    poses = new HashSet<Pose>();
    for (int i = 0; i < seconds * 30; i++)
    {
        cat.Covered = Ledges.Build(screens, now, true);
        cat.Update(1 / 30.0, Ledges.Build(screens, now), 2);
        poses.Add(cat.Pose);
    }
    return cat;
}
Check(Behind(1.5, out _, front, hers).Feet == 700, "holds on while another window covers hers for a moment");
Check(Behind(3.5, out var hops, front, hers).Feet == 600 && hops.Contains(Pose.Leap) && !hops.Contains(Pose.Fall), "hops onto the window in front when it stays there");
Behind(0.1, out var drops, front);
Check(drops.Contains(Pose.Fall), "still falls at once when her window closes");
Check(Behind(8, out drops, new Box { Id = 8, Right = 1920, Bottom = 1032 }, hers).Feet == 1032 && !drops.Contains(Pose.Fall), "hops down when a maximised window covers hers");

var two = Ledges.Build(new[] { screens[0], new Monitor { Left = 1920, Top = 0, Right = 3840, Floor = 1000, CatHeight = 80 } }, new Box[0]);
var walker = Dropped(two, 1800, 1000);
walker.WalkTo(2500);
for (int i = 0; i < 900; i++) { walker.Update(1 / 30.0, two, 2); if (walker.X >= 2500) break; }
Check(walker.X == 2500 && walker.Feet == 1000, "walks onto the next screen");

var climber = new CatBrain(new Random(3)) { X = 500, Feet = 1032 };
bool up = false, down = false;
for (int i = 0; i < 200000; i++)
{
    climber.Update(1 / 30.0, desk, 2);
    if (climber.Pose == Pose.Sit && climber.Feet == 700) up = true;
    if (up && climber.Pose == Pose.Sit && climber.Feet == 1032) down = true;
}
Check(up && down, "hops up onto windows and comes down again by herself");

// A second screen to the left, its taskbar 247 pixels higher than the main one.
var stepped = Ledges.Build(new[] {
    new Monitor { Left = 0, Top = 0, Right = 2560, Floor = 1392, CatHeight = 80 },
    new Monitor { Left = -1920, Top = 113, Right = 0, Floor = 1145, CatHeight = 80 } }, new Box[0]);
var jumper = new CatBrain(new Random(1)) { X = 200 - Half, Feet = 1392 };
jumper.WalkTo(-600);
bool leapt = false; double highest = 0;
for (int i = 0; i < 900; i++)
{
    double before = jumper.Feet;
    jumper.Update(1 / 30.0, stepped, 2);
    leapt |= jumper.Pose == Pose.Leap;
    highest = Math.Max(highest, before - jumper.Feet);
    if (leapt && jumper.Pose == Pose.Sit) break;
}
Check(leapt && highest < 40 && jumper.Feet == 1145 && jumper.X + Half < 0, "jumps up to a higher screen instead of snapping there");

var film = new Box { Id = 20, Right = 1920, Bottom = 1080 };
var elsewhere = new Box { Id = 21, Left = 1920, Right = 3840, Bottom = 1000, Framed = true };
var floating = new Box { Id = 22, Left = 1400, Top = 700, Right = 1880, Bottom = 970 };
var work = new Box { Id = 23, Right = 1920, Bottom = 1032, Framed = true };
bool Filled(params Box[] w) => Ledges.Fullscreen(w, 0, 0, 1920, 1080);
Check(Filled(elsewhere, film), "stays hidden when you switch to a window on another screen");
Check(Filled(floating, film), "a small floating window over the video doesn't bring her back");
Check(!Filled(work, film) && !Filled(work) && !Filled(elsewhere), "comes back when the video is covered or closed");

// --- the new tricks
var flat = Floor(1032);
void Run(CatBrain cat, double seconds, List<Ledge> on) { for (int i = 0; i < seconds * 30; i++) cat.Update(1 / 30.0, on, 2); }
CatBrain Fresh(double middle = 500) => new(new Random(1)) { X = middle - Half, Feet = 1032 };

var hunter = Fresh();
hunter.MouseX = 700; hunter.MouseY = 1000;
var did = new HashSet<Pose>();
for (int i = 0; i < 30 * 16; i++) { hunter.Update(1 / 30.0, flat, 2); did.Add(hunter.Pose); }
Check(did.IsSupersetOf(new[] { Pose.Stalk, Pose.Crouch, Pose.Leap, Pose.Dive }), "stalks and pounces on a resting mouse");

var calm = Fresh();
did.Clear();
for (int i = 0; i < 30 * 600; i++) { calm.Update(1 / 30.0, flat, 2); did.Add(calm.Pose); }
Check(!did.Contains(Pose.Stalk), "never pounces when that is switched off");

var tired = Fresh();
tired.Away = true; Run(tired, 900, flat);
Check(tired.Pose == Pose.Sleep, "sleeps while nobody is there");
tired.Away = false; Run(tired, 0.1, flat);
Check(tired.Pose == Pose.Stretch, "wakes with a stretch when you come back");

var player = Fresh();
var wool = new Yarn(900, 900);
player.Toy = wool;
bool batted = false;
for (int i = 0; i < 30 * 20; i++)
{
    wool.Update(1 / 30.0, flat, 2);
    double before = wool.X;
    player.Update(1 / 30.0, flat, 2);
    batted |= player.Pose == Pose.Crouch && Math.Abs(before - (player.X + Half)) <= 50;
}
Check(batted && wool.Y == 1032, "chases the yarn and bats it");
for (int i = 0; i < 30 * 8; i++) wool.Update(1 / 30.0, flat, 2);
Check(wool.Done, "the yarn is put away again");

foreach (var (at, from, what) in new[] { (900.0, 500, "beside her"), (510.0, 500, "right under her"), (0.0, 300, "in the corner"), (1500.0, 500, "on a window") })
{
    var room = what == "on a window" ? Ledges.Build(screens, new[] { new Box { Id = 30, Left = 1300, Top = 800, Right = 1700, Bottom = 1000 } }) : flat;
    var eater = Fresh(from);
    var snack = new Yarn(at, 700, 0, true);
    eater.Toy = snack; eater.Nap(false, 2);
    bool ate = false;
    for (int i = 0; i < 30 * 40 && !snack.Done; i++) { snack.Update(1 / 30.0, room, 2); eater.Update(1 / 30.0, room, 2); ate |= eater.Pose == Pose.Eat; }
    Check(ate && snack.Bites == 3 && eater.Pose == Pose.Happy, $"wakes up for a treat {what} and eats it");
}
var chaser = Fresh();
chaser.Nap(false, 2);
double nearest = 9999; int leaps = 0; var last = Pose.Sleep;
for (int i = 0; i < 30 * 40; i++)
{
    chaser.LaserX = i < 600 ? 1000 + 400 * Math.Sin(i / 90.0) : 1200;           // waved about, then held still
    chaser.Update(1 / 30.0, flat, 2);
    if (i > 900) nearest = Math.Min(nearest, Math.Abs(chaser.X + Half - 1200));
    if (chaser.Pose == Pose.Leap && last != Pose.Leap) leaps++;
    last = chaser.Pose;
}
Check(nearest < 5 && leaps > 2, "runs after the laser dot and pounces on it");
chaser.LaserX = double.NaN; Run(chaser, 60, flat);
Check(chaser.Feet == 1032, "goes back to normal when the laser is off");

CatBrain Sleepy(bool taken, double bedY = 1032)
{
    var cat = Fresh();
    cat.BedX = 1200; cat.BedY = bedY; cat.BedTaken = taken;
    Run(cat, .1, flat);
    cat.Nap(true, 2); Run(cat, 25, flat);
    return cat;
}
var napper = Sleepy(false);
Check(napper.Pose == Pose.Nest && napper.X + Half == 1200, "walks to her bed for a long nap");
napper.BedX = 1500; Run(napper, .1, flat);
Check(napper.Pose == Pose.Stretch, "wakes when the bed is pulled out from under her");
napper = Sleepy(false); napper.BedX = double.NaN; Run(napper, .1, flat);
Check(napper.Pose == Pose.Stretch, "wakes when the bed is put away");
Check(Sleepy(true).Pose == Pose.Sleep && Sleepy(false, 900).Pose == Pose.Sleep, "sleeps on the spot when the bed is taken or out of reach");

HashSet<Pose> Seen(bool sleepy, bool hot)
{
    var cat = Fresh(); cat.Sleepy = sleepy; cat.Hot = hot;
    var poses = new HashSet<Pose>();
    for (int i = 0; i < 30 * 600; i++) { cat.Update(1 / 30.0, flat, 2); poses.Add(cat.Pose); }
    return poses;
}
Check(Seen(true, false).Contains(Pose.Yawn) && Seen(false, true).Contains(Pose.Pant) && !Seen(false, false).Overlaps(new[] { Pose.Yawn, Pose.Pant }), "yawns when sleepy and pants when hot, and only then");
var load = new Workload();
double free = 1, all = 1;
bool Work(double use, double seconds) { for (double t = 0; t < seconds; t += 2) { all += 2; free += 2 * (1 - use); load.Measure(free, all, 2); } return load.Hot; }
Check(!Work(.1, 60) && !Work(.95, 10) && Work(.95, 20) && Work(.1, 6) && !Work(.1, 30), "only a long stretch of hard work makes her hot");

int washed = 0, slept = 0, chased = 0; bool lost = false;
for (int seed = 0; seed < 4; seed++)
{
    CatBrain a = new(new Random(seed)) { X = 400, Feet = 1032 }, b = new(new Random(seed + 50)) { X = 1100, Feet = 1032 };
    a.Friend = b; b.Friend = a;
    for (int i = 0; i < 30 * 1800; i++)
    {
        double ax = a.X, bx = b.X;
        a.Update(1 / 30.0, flat, 2); b.Update(1 / 30.0, flat, 2);
        double apart = Math.Abs(a.X - b.X);
        if (apart is > 60 and < 90 && a.Pose == b.Pose) { if (a.Pose == Pose.Groom) washed++; if (a.Pose == Pose.Sleep) slept++; }
        if (Math.Abs(a.X - ax) > 2 && Math.Abs(b.X - bx) > 2 && apart < 90) chased++;
        lost |= a.Feet != 1032 || b.Feet != 1032 || a.X < 0 || b.X < 0 || a.X > 1816 || b.X > 1816;
    }
}
Check(washed > 100 && slept > 300 && chased > 30 && !lost, "two cats wash, sleep and run together");

var corner = Fresh(300);
var stuck = new Yarn(0, 1000);
corner.Toy = stuck;
for (int i = 0; i < 30 * 15 && stuck.X == 0; i++) { stuck.Update(1 / 30.0, flat, 2); corner.Update(1 / 30.0, flat, 2); }
Check(stuck.X > 0, "gets the yarn out of a corner");

var tall = Ledges.Build(screens, new[] { new Box { Id = 9, Left = 600, Top = 300, Right = 1100, Bottom = 1020 } });
bool climbed = false, atop = false;
for (int seed = 0; seed < 5 && !atop; seed++)
{
    var cat = new CatBrain(new Random(seed)) { X = 450, Feet = 1032 };
    for (int i = 0; i < 30 * 600 && !atop; i++)
    {
        cat.Update(1 / 30.0, tall, 2);
        climbed |= cat.Pose == Pose.Climb;
        atop = climbed && cat.Pose == Pose.Sit && cat.Feet == 300;
    }
}
Check(climbed && atop, "climbs the side of a window to get on top");

var clockOff = new BreakClock();
int due = 0;
for (int i = 0; i < 51 * 60; i++) if (clockOff.Tick(1, 0)) due++;
clockOff.Tick(1, BreakClock.Pause);
for (int i = 0; i < 49 * 60; i++) if (clockOff.Tick(1, 0)) due++;
Check(due == 1, "one break reminder after 50 minutes, and a pause starts the count again");

var payload = Encoding.ASCII.GetBytes("abc");
Release Offer(string tag, string url, string digest = "sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad") =>
    Release.Newer(new MemoryStream(Encoding.UTF8.GetBytes(
        $"{{\"tag_name\":\"{tag}\",\"draft\":false,\"prerelease\":false,\"assets\":[{{\"name\":\"TaskbarKitty.exe\",\"browser_download_url\":\"{url}\",\"digest\":\"{digest}\"}}]}}")), new Version(1, 1, 0, 0));
const string Good = "https://github.com/mokingcs/taskbarkitty/releases/download/v1.2.0/TaskbarKitty.exe";
Check(Offer("v1.2.0", Good)?.Matches(payload) == true, "takes a newer release whose checksum matches");
Check(Offer("v1.2.0", Good)!.Matches(new byte[] { 1 }) == false, "refuses a download with the wrong checksum");
Check(Offer("v1.1.0", Good) == null && Offer("v1.0.0", Good) == null, "ignores the same or an older version");
const string ForMac = "https://github.com/mokingcs/taskbarkitty/releases/download/v1.2.0/TaskbarKitty-mac.zip";
Release Pick(string json, string file) => Release.Newer(new MemoryStream(Encoding.UTF8.GetBytes(json)), new Version(1, 1, 0, 0), file);
string both = $"{{\"tag_name\":\"v1.2.0\",\"draft\":false,\"prerelease\":false,\"reactions\":{{\"+1\":3}},\"author\":{{\"name\":\"x\"}},\"assets\":[{{\"name\":\"TaskbarKitty.exe\",\"browser_download_url\":\"{Good}\",\"digest\":\"sha256:aa\"}},{{\"name\":\"TaskbarKitty-mac.zip\",\"browser_download_url\":\"{ForMac}\",\"digest\":\"sha256:bb\"}}]}}";
Check(Pick(both, "TaskbarKitty.exe")?.Sha256 == "aa" && Pick(both, "TaskbarKitty-mac.zip")?.Url == ForMac && Pick(both, "Other.zip") == null, "Windows and Mac each take their own download");
Check(Pick(both.Replace("\"draft\":false", "\"draft\":true"), "TaskbarKitty.exe") == null && Pick(both.Replace("\"prerelease\":false", "\"prerelease\":true"), "TaskbarKitty.exe") == null, "leaves drafts and test releases alone");
foreach (string odd in new[] { "null", "[]", "{}", "3", "{\"message\":\"API rate limit exceeded\"}", "{\"tag_name\":\"v9.0\",\"draft\":false,\"prerelease\":false,\"assets\":null}", "{\"tag_name\":\"v9.0\",\"draft\":false,\"prerelease\":false,\"assets\":[null]}" })
    if (Pick(odd, "TaskbarKitty.exe") != null) Check(false, "took " + odd);
foreach (string broken in new[] { "", "<html>", "{\"tag_name\":" })
    try { if (Pick(broken, "TaskbarKitty.exe") != null) Check(false, "took " + broken); } catch (Exception e) when (e is System.Xml.XmlException || e is FormatException) { }
Check(true, "shrugs off odd and broken answers");
Check(Offer("v1.2.0", "https://example.com/TaskbarKitty.exe") == null && Offer("v1.2.0", Good, "") == null, "ignores other sites and releases without a checksum");

string self = typeof(CatArt).Assembly.Location;
var own = typeof(CatArt).Assembly.GetName().Version!;
Check(!Release.IsNewer(self, own) && Release.IsNewer(self, new Version(0, 9, 0, 0)), "refuses an exe that is not newer, whatever the tag says");

var moved = new DateTime(2026, 5, 6);
Hat On(int y, int m, int d) => Season.HatFor(new DateTime(y, m, d), moved);
Check(On(2026, 10, 24) == Hat.Autumn && On(2026, 10, 31) == Hat.Witch && On(2026, 12, 31) == Hat.Party && On(2027, 1, 1) == Hat.Party && On(2027, 1, 2) == Hat.Winter, "dresses up for Halloween and New Year");
Check(On(2026, 5, 6) == Hat.None && On(2027, 5, 6) == Hat.Party && On(2027, 5, 7) == Hat.None, "celebrates the day she moved in, from the next year on");

string cats = Path.Combine(outDir, "cats");
if (Directory.Exists(cats)) Directory.Delete(cats, true);
CatArt.WriteTemplate(cats);
byte[] good = File.ReadAllBytes(Path.Combine(cats, "Template", "Loewie.png"));
Check(CatArt.FindCats(cats)!.Length == 0 && CatArt.Cats.Length == 1, "the template itself is not a cat");
File.WriteAllBytes(Path.Combine(cats, "Luna.png"), good);
File.WriteAllBytes(Path.Combine(cats, "Loewie.png"), good);
File.WriteAllBytes(Path.Combine(cats, "Half.png"), good[..(good.Length / 2)]);
File.WriteAllText(Path.Combine(cats, "Text.png"), "not a picture at all, only some words that go on for a bit");
File.WriteAllBytes(Path.Combine(cats, "Empty.png"), Array.Empty<byte>());
File.WriteAllBytes(Path.Combine(cats, "Small.png"), Png(new uint[100], 10, 10));
var refused = CatArt.FindCats(cats)!;
Check(CatArt.Cats.SequenceEqual(new[] { "Loewie", "Luna" }) && refused.Length == 5, "takes a good cat from the folder and says what is wrong with the others");
Check(CatArt.FindCats(cats) == null, "doesn't read the folder again when nothing changed");
File.Delete(Path.Combine(cats, "Luna.png"));
Check(art.Render(Pose.Sit, 1, false, Hat.None, S, 1).SequenceEqual(art.Render(Pose.Sit, 1, false, Hat.None, S)), "a cat whose file disappears turns back into the tabby");
Directory.Delete(cats, true);
CatArt.FindCats(cats);

foreach (var (name, wav, seconds) in new[] { ("meow", Sounds.Meow(), .75), ("purr", Sounds.Purr(), 3.0) })
{
    File.WriteAllBytes(Path.Combine(outDir, name + ".wav"), wav);
    var heard = Enumerable.Range(0, (wav.Length - 44) / 2).Select(i => Math.Abs((int)BitConverter.ToInt16(wav, 44 + i * 2))).ToList();
    Check(Math.Abs(heard.Count / 22050.0 - seconds) < .01 && heard.Max() is > 8000 and < 13000 && heard[^1] < 200, $"a {name} is {seconds} seconds long, not too loud, and ends softly");
}

for (int cat = 0; cat < CatArt.Cats.Length; cat++)
    foreach (var pose in new[] { Pose.Sit, Pose.Walk, Pose.Sleep, Pose.Groom, Pose.Happy, Pose.Crouch, Pose.Stalk, Pose.Stretch, Pose.Meow, Pose.Eat, Pose.Nest, Pose.Yawn, Pose.Pant })
        for (double t = 0; t < 2.5; t += 0.1)
            if (!art.Render(pose, t, false, Hat.None, S, cat).Skip((H - 1) * W).Any(p => p >> 24 > 100))
                Check(false, $"{CatArt.Cats[cat]} {pose} floats at t={t:0.00}");
Check(true, "every cat keeps its paws on the taskbar");

// the moves, one row per cat, for looking at
var tricks = new[] { (Pose.Sit, 1.0), (Pose.Crouch, 0.1), (Pose.Leap, 0.1), (Pose.Dive, 0.1), (Pose.Climb, 0.1), (Pose.Stalk, 0.3), (Pose.Stretch, 1.25), (Pose.Meow, 0.5), (Pose.Eat, 0.1), (Pose.Eat, 2.1), (Pose.Parachute, 1.0), (Pose.Nest, 1.0), (Pose.Nest, 10.0), (Pose.Yawn, 1.2), (Pose.Pant, .1) };
var extra = new uint[tricks.Length * W * CatArt.Cats.Length * H];
for (int cat = 0; cat < CatArt.Cats.Length; cat++)
    for (int i = 0; i < tricks.Length; i++)
    {
        var img = art.Render(tricks[i].Item1, tricks[i].Item2, false, Hat.None, S, cat);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                extra[(cat * H + y) * tricks.Length * W + i * W + x] = OnTop(img[y * W + x], 0xFF7FB2E0);
    }
File.WriteAllBytes(Path.Combine(outDir, "tricks.png"), Png(extra, tricks.Length * W, CatArt.Cats.Length * H));

// her things, larger
var things = new[] { (Thing.Yarn, 0), (Thing.Yarn, 6), (Thing.Treat, 0), (Thing.Treat, 1), (Thing.Treat, 2), (Thing.Laser, 0), (Thing.Bed, 0) };
var shelf = new uint[things.Length * W * 2 * H * 2];
for (int i = 0; i < things.Length; i++)
{
    var img = art.Render(things[i].Item1, things[i].Item2, S * 2);
    for (int y = 0; y < H * 2; y++) for (int x = 0; x < W * 2; x++) shelf[y * things.Length * W * 2 + i * W * 2 + x] = OnTop(img[y * W * 2 + x], 0xFF7FB2E0);
}
File.WriteAllBytes(Path.Combine(outDir, "things.png"), Png(shelf, things.Length * W * 2, H * 2));

// --- contact sheet
var cells = new List<uint[]>();
foreach (var hat in hats)
    foreach (var (pose, t, left) in new[] {
        (Pose.Sit, 1.0, false), (Pose.Walk, 0.15, false), (Pose.Walk, 0.43, true), (Pose.Groom, 0.2, false), (Pose.Happy, 0.6, false),
        (Pose.Sleep, 1.0, false), (Pose.Sleep, 10.0, false), (Pose.Sleep, 30.0, false), (Pose.Held, 0.3, false), (Pose.Parachute, 1.0, false) })
        cells.Add(art.Render(pose, t, left, hat, S));
int cols = 10, rows = hats.Length, bar = 12;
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
        const int crop = 24, left = 17, top = 6;        // cat units; 24 * 4 / 3 = 32
        int n = 32 * k, big = Math.Max(4, 4 * k); var o = new uint[n * n];
        var img = art.Render(Pose.Sit, 1, false, Hat.None, big);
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
