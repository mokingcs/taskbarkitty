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
if (args.Length > 1 && args[0].StartsWith("--sync")) return RealServer.Test(args);        // see tools/test-server.sh
string outDir = args.Length > 0 ? args[0] : "preview";
Directory.CreateDirectory(outDir);
var art = new CatArt();
void Check(bool ok, string what) { if (!ok) { Console.Error.WriteLine("FAIL: " + what); Environment.Exit(1); } Console.WriteLine("ok: " + what); }

// --- art: her paws must reach the last pixel row, which sits on the taskbar's top edge
var hats = new[] { Hat.None, Hat.Winter, Hat.Summer, Hat.Autumn, Hat.Witch, Hat.Party, Hat.Bow, Hat.Crown, Hat.Wreath, Hat.Cap };
foreach (var hat in hats)
    foreach (var pose in new[] { Pose.Sit, Pose.Walk, Pose.Sleep, Pose.Groom, Pose.Happy })
        for (double t = 0; t < (pose == Pose.Sleep ? 50 : 5); t += pose == Pose.Sleep ? 0.5 : 0.05)
            if (!art.Render(pose, t, false, hat, S).Skip((H - 1) * W).Any(p => p >> 24 > 100))
                Check(false, $"{hat} {pose} floats at t={t:0.00}");
Check(true, "every grounded pose touches the taskbar in every frame");
{
    var strides = Enumerable.Range(0, 16).Select(i => art.Render(Pose.Run, i / 14.0 + 1e-4, false, Hat.None, S).Skip((H - 1) * W).Any(p => p >> 24 > 100)).ToList();
    Check(strides.Contains(true) && strides.Contains(false), "a run touches the taskbar and leaves it");
}
for (int size = CatArt.Smallest; size <= CatArt.Largest; size++)
    foreach (double zoom in new[] { 1, 1.25, 1.5, 1.75, 2, 2.5 })
        foreach (var pose in new[] { Pose.Sit, Pose.Walk, Pose.Sleep })
        {
            double k = CatArt.Scale(size, zoom), wide = CatArt.W * k, high = CatArt.H * k;
            var px = art.Render(pose, 0, false, Hat.None, k);
            if (wide % 1 != 0 || high % 1 != 0 || px.Length != wide * high || !px.Skip((int)((high - 1) * wide)).Any(p => p >> 24 > 100)) Check(false, $"{pose} floats at size {size}, zoom {zoom}");
        }
Check(CatArt.SizeWas(1) == CatArt.Normal, "also at every size of the slider, on every kind of screen");
{
    double k = CatArt.Scale(CatArt.Largest, 2);
    art.Render(Pose.Sit, 0, true, Hat.Winter, k);
    var watch = System.Diagnostics.Stopwatch.StartNew();
    for (int i = 1; i <= 24; i++) art.Render(Pose.Sit, i / 12.0, true, Hat.Winter, k);
    Console.WriteLine($"one picture of the largest cat on a 200% screen takes {watch.Elapsed.TotalMilliseconds / 24:0.0} ms");
}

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
walker.Stroll(2500);
for (int i = 0; i < 900; i++) { walker.Update(1 / 30.0, two, 2); if (walker.Look == Pose.Run) Check(false, "a stroll is no run"); if (walker.X >= 2500) break; }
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
jumper.Stroll(-600);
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

// calm
var quietly = Fresh(); quietly.Calm = true; quietly.Fondness = 4; quietly.MouseX = 700; quietly.MouseY = 1000; quietly.Typing = true;
did.Clear();
for (int i = 0; i < 30 * 3600; i++) { quietly.Update(1 / 30.0, Ledges.Build(new[] { new Monitor { Right = 1920, Floor = 1032, CatHeight = 60 } }, new[] { new Box { Id = 7, Left = 600, Top = 700, Right = 1400, Bottom = 1032 } }), 2); did.Add(quietly.Pose); }
Check(did.SetEquals(new[] { Pose.Sit, Pose.Groom, Pose.Sleep, Pose.Stretch }) && quietly.X == 500 - Half, "calm, she stays where she is for an hour");
quietly.LaserX = 900; quietly.Toy = new Yarn(800, 1032); did.Clear();
for (int i = 0; i < 30 * 20; i++) { quietly.Update(1 / 30.0, flat, 2); did.Add(quietly.Pose); }
Check(!did.Contains(Pose.Walk) && !did.Contains(Pose.Leap), "and runs after nothing");
quietly.LaserX = double.NaN; quietly.Toy = new Yarn(800, 1032, 0, Toss.Treat); double quickest = 0, stood = quietly.X;
for (int i = 0; i < 30 * 60 && quietly.Pose != Pose.Eat; i++) { quietly.Update(1 / 30.0, flat, 2); quickest = Math.Max(quickest, Math.Abs(quietly.X - stood)); stood = quietly.X; }
Check(quietly.Pose == Pose.Eat && quickest < 1.6, "but walks over for a treat");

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
    var snack = new Yarn(at, 700, 0, Toss.Treat);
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

napper = Fresh(); napper.BedY = 1032;         // put away, though where it stood is still known
napper.Nap(true, 2); Run(napper, 5, flat);
Check(napper.Pose == Pose.Sleep && napper.X + Half == 500, "sleeps on the spot when there is no bed any more");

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

// --- working, reminders, quiet hours, friendship, the box, the mouse and the weather
var worker = Fresh();
worker.BedX = 1200; worker.BedY = 1032; worker.Focus = true;
Run(worker, 60, flat);
Check(worker.Pose == Pose.Nest, "goes to bed while you focus");
worker.Pet(); Run(worker, 1, flat);
bool purred = worker.Pose == Pose.Happy;
Run(worker, 30, flat);
Check(purred && worker.Asleep, "can be petted meanwhile, and goes back to sleep");
foreach (var what in new[] { Toss.Yarn, Toss.Mouse, Toss.Treat })
{
    var thrown = new Yarn(800, 1000, 0, what); worker.Toy = thrown;
    bool awake = false;
    for (int i = 0; i < 30 * 90 && !thrown.Done; i++) { thrown.Update(1 / 30.0, flat, 2); worker.Update(1 / 30.0, flat, 2); awake |= worker.Pose == (what == Toss.Yarn ? Pose.Crouch : what == Toss.Mouse ? Pose.Happy : Pose.Eat); }
    worker.Toy = null; Run(worker, 30, flat);
    Check(awake && worker.Pose == Pose.Nest, "wakes up for " + what.ToString().ToLowerInvariant() + " while you focus, and goes back to bed");
}
worker.LaserX = 700; Run(worker, 10, flat); bool lit = !worker.Asleep && Math.Abs(worker.X + Half - 700) < 100;
worker.LaserX = double.NaN; Run(worker, 30, flat);
Check(lit && worker.Pose == Pose.Nest, "and for the laser");
worker.Stroll(300); bool walked = false; for (int i = 0; i < 30 * 30; i++) { worker.Update(1 / 30.0, flat, 2); walked |= worker.X == 300; }
Run(worker, 60, flat);
Check(walked && worker.Pose == Pose.Nest, "and for a walk");
worker.Meow(); Run(worker, 1, flat); bool meowed = worker.Pose == Pose.Meow; Run(worker, 60, flat);
Check(meowed && worker.Pose == Pose.Nest, "and for a meow");
worker.Away = true; worker.Toy = new Yarn(800, 1032); Run(worker, 5, flat);
Check(worker.Asleep, "but not when you have walked off");
worker.Away = false; worker.Toy = null; Run(worker, 60, flat);
var dozing = Fresh(); dozing.Nap(true, 2); dozing.Focus = true; dozing.Toy = new Yarn(800, 1032); Run(dozing, 2, flat);
Check(!dozing.Asleep, "also when she was asleep before you began");
Run(worker, 3000, flat);
Check(worker.Asleep, "sleeps until the time is up");
worker.Focus = false; worker.Away = true; worker.Wake();
Run(worker, 1, flat); bool stretched = worker.Pose == Pose.Stretch;
Run(worker, 2.5, flat);
Check(stretched && worker.Pose == Pose.Meow, "then stretches and meows, even when you have just walked off");
Run(worker, 10, flat);
Check(worker.Pose == Pose.Sleep, "and sleeps on until you are back");
worker.Away = false; worker.Focus = true; Run(worker, 60, flat); worker.Focus = false; Run(worker, .1, flat);
Check(worker.Pose == Pose.Stretch, "wakes when you stop early");

var kept = new Dictionary<string, string>();
string Get(string n) => kept.TryGetValue(n, out var v) ? v : "";
void Set(string n, string v) => kept[n] = v;
var noon = new DateTime(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);       // a Monday
new FocusTimer(Get, Set).Start(25, noon);
var again = new FocusTimer(Get, Set);
Check(again.Running && again.MinutesLeft(noon.AddMinutes(5)) == 20 && again.Tick(noon.AddMinutes(24)) == null && again.Tick(noon.AddMinutes(25)) is { Minutes: 25, Late: false } && !again.Running, "a focus timer survives a restart and ends once");
new FocusTimer(Get, Set).Start(25, noon);
Check(new FocusTimer(Get, Set).Tick(noon.AddHours(9)) is { Late: true, Minutes: 0 } && !new FocusTimer(Get, Set).Running, "and says nothing when the PC was off");
kept["Focus"] = noon.AddMinutes(25).Ticks + ",25";
Check(new FocusTimer(Get, Set).MinutesLeft(noon.AddMinutes(5)) == 20, "one that version 1.3 started goes on");
FocusTimer.Finished? OpenEnd(int until, int tick)
{
    var t = new FocusTimer(Get, Set); t.Start(0, noon, "50% of ch. 3, really");
    for (int m = 1; m <= until; m++) { var f = (m % 7 == 0 ? t = new FocusTimer(Get, Set) : t).Tick(noon.AddMinutes(m)); if (f != null) return f; }
    return tick == 0 ? t.Stop(noon.AddMinutes(until)) : t.Tick(noon.AddMinutes(tick));
}
Check(OpenEnd(37, 0) is { Minutes: 37, Goal: "50% of ch. 3, really", Late: false }, "counts up until you stop, also after a restart");
Check(OpenEnd(40, 600) is { Minutes: 40, Late: true } && OpenEnd(500, 0) is { Minutes: 180 }, "a forgotten one doesn't go on all night");

const string Awkward = "tea; at 4:00, 50% & \u00e9clairs | x=y";
var notes = new Reminders(Get, Set);
notes.Add("later", noon.AddHours(1)); notes.Add(Awkward, noon.AddMinutes(5)); notes.Add("never", noon.AddMinutes(6));
notes = new Reminders(Get, Set);
Check(notes.Waiting.Count == 3 && notes.Waiting[0].What == Awkward, "reminders survive a restart, whatever is in them");
notes.Remove(notes.Waiting[1]);
Check(notes.Tick(noon) == null && notes.Tick(noon.AddMinutes(5)) == Awkward && notes.Tick(noon.AddMinutes(7)) == null, "each comes once, on time, unless cancelled");
Check(notes.Tick(noon.AddHours(5))!.StartsWith("later (this was for "), "one that was missed is still said");

var calmly = new QuietTimes(Get, Set) { Mode = QuietTimes.Kind.Hide, From = 22, Until = 8 };
DateTime At(int day, int hour) => new(2026, 12, day, hour, 30, 0);
Check(calmly.Hides(At(28, 23)) && calmly.Hides(At(29, 7)) && !calmly.Hides(At(29, 8)) && !calmly.Hides(At(28, 21)), "quiet hours run past midnight");
calmly.Skip(At(28, 23));
Check(!calmly.Hides(At(29, 3)) && calmly.Silent(At(29, 3)) && calmly.Hides(At(29, 22)), "calling her back lasts until the next quiet hours, and she stays silent");
calmly.Weekdays = true;                     // the 26th was a Saturday
Check(calmly.Hides(At(26, 3)) && !calmly.Hides(At(26, 23)) && !calmly.Hides(At(28, 3)) && calmly.Hides(At(28, 23)), "weekdays only counts from the evening it starts");
calmly = new QuietTimes(Get, Set) { From = 9, Until = 17, Mode = QuietTimes.Kind.NoSounds };
Check(calmly.Weekdays && calmly.Silent(At(28, 9)) && !calmly.Silent(At(28, 17)) && !calmly.Hides(At(28, 9)), "or during work, only without sound");
calmly.Until = 9;
Check(!calmly.Silent(At(28, 9)), "from nine until nine is never");

kept.Clear();
var journal = new Journal(null, "test");
var book = new Diary(Get, Set, journal);
var monday = new DateTime(2026, 12, 28);
for (int i = 0; i < 14; i++) book.Note(Deed.Petted, monday);
for (int i = 0; i < 3; i++) book.Note(Deed.Ate, monday);
for (int i = 0; i < 7300; i++) book.Tick(1, monday, true);
Check(book.Lines(monday, monday)[0] == "Today: 14 pets, 3 treats, 2 hours asleep", "keeps a diary");
Check(new Diary(Get, Set, journal).Lines(monday.AddDays(1), monday).Take(2).SequenceEqual(new[] { "Today: a quiet day", "Yesterday: 14 pets, 3 treats, 2 hours asleep" }), "and turns the page at midnight");
Check(new Diary(Get, Set, journal).Lines(monday.AddDays(5), monday)[1] == "Still getting to know you", "yesterday is only ever the day before");
book = new Diary(Get, Set, journal);
var told = new List<string>(); int days = 0;
for (; days < 100 && book.Bond < 4; days++) for (int i = 0; i < 50; i++) { var said = book.Note(i % 2 == 0 ? Deed.Petted : Deed.Played, monday.AddDays(10 + days)); if (said != null) told.Add(said); }
Check(days is > 15 and < 25 && told.Count == 4 && told[1].Contains("bow") && told[3].Contains("crown"), $"best friends in {days} days, however often you click");
Check(new Diary(Get, Set, journal).Bond == 4, "and still friends after a restart");

Check(new Diary(n => n == "Friendship" ? "155" : "", Set, journal = new Journal(null, "x")).Bond == 3 && new Diary(n => n == "Friendship" ? "155" : "", Set, journal).Bond == 3 && journal.Total("points") == 155, "friends from before the journal stay friends");

// --- studying, her finds and the server
string folder = Path.Combine(Path.GetTempPath(), "kitty-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(folder);
var idler = Fresh();
Companion Person(Dictionary<string, string> settings, string? file, Func<string, string, byte[], byte[]>? post = null) =>
    new(n => settings.TryGetValue(n, out var v) ? v : "", (n, v) => settings[n] = v, _ => throw new IOException(), post ?? ((_, _, _) => throw new IOException("no answer")), file);
var local = new DateTime(2026, 12, 28, 12, 0, 0, DateTimeKind.Local);
var said1 = new List<string>();
void Pass(Companion who, double minutes) { for (double end = minutes * 60, t = 0; t < end; t += 10) { local = local.AddSeconds(10); var s = who.Tick(10, local, 0, 0, false, idler, null); if (s != null) said1.Add(s); } }
var mine = new Dictionary<string, string>();
var me = Person(mine, Path.Combine(folder, "a.txt"));
me.Study.Target = 2;
me.StartFocus(25, "finish chapter 3", local.ToUniversalTime());
Pass(me, 25.5);
Check(said1.Count == 1 && said1[0].StartsWith("25 minutes done.") && said1[0].Contains("a golden fish") && said1[0].Contains("Did you finish \"finish chapter 3\"?"), "a session ends with a fish, a find and a question");
Check(me.Present is { What: Toss.Gift } && me.Collection.Counts.Sum() == 1 && me.Study.Fish == 1 && me.Focus.OnBreak && me.Diary.Bond == 0 && me.Journal.Total("points") == 3, "and a break");
me.Present = null;
me.Answer(1, local.ToUniversalTime());
Check(me.Question == null && me.Study.Lines(local).Contains("Last goal: finish chapter 3 (partly done)") && me.Study.Lines(local).Contains("This week: 25 minutes, 1 of 2 days"), "remembers what you answered");
Pass(me, 2);
Check(me.Present is { What: Toss.Yarn }, "wants to play in the break");
Pass(me, 3.5);
Check(said1.Count == 2 && me.Question == "Ready for another round?" && !me.Focus.OnBreak && me.Present == null, "then asks whether you go on");
me.Answer(0, local.ToUniversalTime());
Check(me.Focus.Running && me.Focus.Goal == "finish chapter 3" && me.Focus.MinutesLeft(local.ToUniversalTime()) == 25, "with the same goal when it wasn't done");
Pass(me, 3); me.StopFocus(local.ToUniversalTime());
Check(me.Study.Fish == 1 && me.Collection.Counts.Sum() == 1 && me.Study.Sessions.Count == 2 && me.Question != null && !me.Focus.OnBreak, "three minutes count, though they earn nothing");
me.Answer(2, local.ToUniversalTime());
me.Did(Deed.Feasted); me.Did(Deed.Feasted);
Check(me.Study.Fish == 0, "a fish can be eaten once");
Pass(me, .2); local = local.AddDays(1); said1.Clear();
me.StartFocus(0, "", local.ToUniversalTime()); Pass(me, 52); me.StopFocus(local.ToUniversalTime()); Pass(me, .2);
// the bell, when luck had already brought her the star
Check(said1.Count == 1 && said1[0].Contains("2 days this week") && said1[0].Contains("2 golden fish") && (said1[0].Contains("a fallen star") || said1[0].Contains("a golden bell")) && me.Question == null, "the week's plan brings something rare");
Check(Study.FishFor(14) == 0 && Study.FishFor(15) == 1 && Study.FishFor(49) == 1 && Study.FishFor(180) == 7, "a fish for every 25 minutes, and one for 15");
Check(me.Study.DaysThisWeek(local.AddDays(5)) == 2 && me.Study.DaysThisWeek(local.AddDays(6)) == 0, "a week starts on Monday");

// subjects
var plain = new Dictionary<string, string>();
var pupil = Person(plain, null);
Check(pupil.Study.AddSubject("  Maths ") == "Maths" && pupil.Study.AddSubject("maths") == "Maths" && pupil.Study.AddSubject(" ") == null && pupil.Study.AddSubject("Fran\u00e7ais, a/b") != null && pupil.Study.Subjects.Count == 2, "keeps a list of subjects");
Check(Person(plain, null).Study.Subjects.SequenceEqual(pupil.Study.Subjects), "also after a restart");
var late = new DateTime(2026, 12, 29, 1, 30, 0, DateTimeKind.Local);
pupil.StartFocus(0, "a/b, 100%", late.ToUniversalTime(), "Fran\u00e7ais, a/b");
var halfway = Person(plain, null).Focus;
Check(halfway.Subject == "Fran\u00e7ais, a/b" && halfway.Goal == "a/b, 100%" && halfway.Open, "a restart keeps the subject you are working on");
pupil.StartFocus(25, "", late.AddMinutes(40).ToUniversalTime(), "Maths");
Check(pupil.Focus.Subject == "Maths" && pupil.Question == null && !pupil.Focus.OnBreak && pupil.Study.Sessions.Single() is { Minutes: 40, Subject: "Fran\u00e7ais, a/b", Goal: "a/b, 100%" }, "goes from one subject straight to the next");
Check(pupil.Study.Sessions[0].Day == new DateTime(2026, 12, 28) && Study.DayOf(new DateTime(2026, 12, 29, 5, 0, 0)) == new DateTime(2026, 12, 29), "half past one still belongs to the evening before");
pupil.StopFocus(late.AddMinutes(50).ToUniversalTime());
Check(pupil.Last is { Minutes: 10, Subject: "Maths", Fish: 0 }, "remembers what came of it");
pupil.Study.RemoveSubject("Maths");
Check(pupil.Study.Subjects.Count == 1 && pupil.Study.Sessions.Count == 2 && Person(plain, null).Study.Subjects.Count == 1, "a subject can go, and what you did for it stays");
pupil.Journal.Set("s/old", late.Ticks + ",30,2026-12-01,3,read%20a%2Fb");
Check(pupil.Study.Sessions.Single(s => s.Goal == "read a/b") is { Subject: "", Outcome: Outcome.Done }, "sessions from before there were subjects still read");

var wordy = Person(new Dictionary<string, string>(), null);
string farthest = string.Concat(Enumerable.Repeat("\u732b", 80)), widest = wordy.Study.AddSubject(string.Concat(Enumerable.Repeat("\u5b66", 40)));
wordy.StartFocus(0, farthest, late.ToUniversalTime(), widest); wordy.StopFocus(late.AddMinutes(30).ToUniversalTime());
Check(widest.Length == 30 && wordy.Study.Sessions.Single() is var w1 && w1.Goal.Length > 70 && farthest.StartsWith(w1.Goal) && w1.Subject == widest, "the longest goal and subject fit in the journal, in any script");

var table = Person(new Dictionary<string, string>(), null).Study;
table.Tell(table.Log(50, "=1+1; \"quoted\"", late.ToUniversalTime(), Study.DayOf(late), "Fran\u00e7ais"), Outcome.Partly);
table.Log(20, "", late.AddDays(1).ToUniversalTime(), Study.DayOf(late.AddDays(1)), "-x");
Check(table.Csv(';') == "Date;Start;Minutes;Subject;Goal;Finished;Counts for\r\n2026-12-29;01:30;50;Fran\u00e7ais;\"'=1+1; \"\"quoted\"\"\";Partly;2026-12-28\r\n2026-12-30;01:30;20;'-x;;;2026-12-29\r\n", "saves your time for a spreadtable, without formulas");
Check(table.Csv(',').Split("\r\n")[1].Split(',').Length == 7, "also with commas");

Check(Shortcut.Read("3,KeyS,83", false) is { } s1 && s1.Title(false) == "Ctrl + Alt + S" && s1.Kept == "3,KeyS,83" && Shortcut.Read("12,KeyQ,65", true) is { MacKey: 12 } s2 && s2.Title(true) == "\u21e7\u2318A", "a shortcut goes by the letter on Windows and by the place on a Mac");
foreach (string bad in new[] { null!, "", "1,KeyC,67", "4,KeyA,65", "0,F5,116", "3,Space,32", "11,KeyS,83", "3,Key S,83", "-1,KeyS,83", "3,KeyS" }) if (Shortcut.Read(bad, false) != null) Check(false, "took the keys " + bad);
Check(Shortcut.Read("8,KeyC,67", true) == null && Shortcut.Read("3,Quote,65", true) == null && Shortcut.Read("1,F5,116", false) != null, "but never one that every program uses");

// her window
var place = new Home();
var panel = new Panel(pupil, place);
Check(Panel.Page().Contains("font/woff2;base64,d09G") && panel.News(late).Count == 0, "the page has its lettering, and is told nothing before it is ready");
panel.Got("ready", late);
var news = panel.News(late);
Check(news.Count == 4 && news[0].StartsWith("pictures(") && news[0].Contains("data:image/png;base64,iVBOR") && news.All(n => n.All(ch => ch is >= ' ' and <= '~')) && panel.News(late).Count == 0, "then it gets everything once");
panel.Got("start\n25\n</script>\u2028\"\\\nx", late.ToUniversalTime());
news = panel.News(late);
Check(pupil.Focus.Running && pupil.Focus.Length == 25 && news.Any(n => n.StartsWith("state(")) && !string.Concat(news).Contains("</"), "a subject with markup in it does no harm");
foreach (string odd in new[] { "", "start", "start\n-5\na\nb", "start\n9999\na\nb", "answer\n7", "find\n99", "cat\n50", "hat\n8", "switch\nNothing\n1", "quiet\n1\n30\n8\n0", "target\n1", "size\n3", "size\n17", "???\n1" }) panel.Got(odd, late.ToUniversalTime());
Check(pupil.Focus.Length == 25 && place.Hat == 0 && place.Cat == 0 && pupil.Study.Target == 0 && place.On.Count == 0 && panel.News(late).Count == 0, "and nonsense is left alone");
panel.Got("size\n13", late); panel.Got("switch\nBox\n1", late); panel.Got("switch\nPaws\n0", late); panel.Got("quiet\n2\n23\n7\n1", late); panel.Got("stop", late.AddMinutes(20).ToUniversalTime());
Check(place.Size == 13 && place.On.Contains("Box") && !pupil.Paws && pupil.Quiet is { Mode: QuietTimes.Kind.Hide, From: 23, Until: 7, Weekdays: true } && pupil.Last.Fish == 1, "does what is clicked");

panel.Got("play\nyarn", late); panel.Got("play\nrm", late); panel.Got("csv", late); panel.Got("hat2\n6", late); panel.Got("switch\nCalm\n1", late);
Check(place.Played == "yarn " && place.Saved.StartsWith("Study time.csv\nDate;Start") && place.SecondHat == 6 && place.Hat == 0 && place.On.Contains("Calm"), "plays, saves, and dresses the second cat");
panel.News(late); panel.Got("shortcut\n3\nKeyS\n83", late); bool set1 = panel.News(late).Any(n => n.Contains("Ctrl + Alt + S")); panel.Got("shortcut\n3\nKeyX\n88", late); bool told1 = panel.News(late).Any(n => n.Contains("taken")); panel.Got("shortcut\n1\nKeyC\n67", late);
Check(set1 && told1 && panel.News(late).Any(n => n.StartsWith("say(")) && place.Keys!.Key == 'S', "keeps the keys it has when others can't be used");
panel.Got("shortcut\n", late); Check(place.Keys == null, "and can do without");
panel.Got("update", late); Check(place.Checked == 1, "the button looks for an update");

// putting a session right, what there is to do, and exams
{
    var c = Person(new Dictionary<string, string>(), null);
    var midday = new DateTime(2026, 12, 28, 12, 0, 0, DateTimeKind.Local);
    var p = new Panel(c, new Home()); p.Got("ready", midday);
    string one = c.Study.Log(100, "", midday.ToUniversalTime(), midday.Date, "Maths"); int fish = c.Study.Fish;
    p.Got("correct\n" + one + "\n30\nFrench", midday);
    Check(c.Study.Sessions.Single() is { Minutes: 30, Subject: "French" } && c.Study.Fish == fish, "a session can be put right, and the fish stay");
    p.Got("remove\n" + one + "\n1", midday); Check(c.Study.Sessions.Count == 0 && c.Study.Fish == fish, "or removed");
    p.Got("remove\n" + one + "\n0", midday); Check(c.Study.Sessions.Single() is { Minutes: 30, Subject: "French" }, "and put back as it was");
    p.Got("log\n2026-12-28\n09:00\n45\nBiology", midday.ToUniversalTime()); p.Got("log\n2026-12-27\n01:30\n20\n", midday.ToUniversalTime());
    Check(c.Study.Sessions.Count == 3 && c.Study.Sessions[0] is { Minutes: 20, Subject: "" } n1 && n1.Day == new DateTime(2026, 12, 27) && n1.Utc.ToLocalTime() == new DateTime(2026, 12, 28, 1, 30, 0) && c.Study.Sessions[1].Subject == "Biology", "one you forgot can be added, also at night");
    foreach (string odd in new[] { "log\n2026-12-28\n11:50\n45\nx", "log\n2026-12-28\nx\n45\nx", "log\n2026-12-28\n09:00\n0\nx", "correct\n" + one + "\n0\nx", "correct\ng/1\n5\nx", "remove\nc/a/b\n1", "todone\n" + one, "rounds\n9\n25\n5\n15\nx\ny", "rounds\n4\n25\n5", "exam\nMaths\nsoon", "goal\n5000", "noise\n9" }) p.Got(odd, midday.ToUniversalTime());
    Check(c.Study.Sessions.Count == 3 && !c.Focus.Running && c.Study.Exams.Count == 0 && c.Noise == 0, "never one that is still to come, and no nonsense");

    p.Got("todo\nMaths\nExercise 3, a/b", midday); p.Got("todo\nMaths\nRead", midday); p.Got("todo\nMaths\n  ", midday);
    Check(c.Study.Todos.Select(t => t.Text).SequenceEqual(new[] { "Exercise 3, a/b", "Read" }), "keeps a list of what there is to do, in your order");
    c.StartFocus(0, "Exercise 3, a/b", midday.ToUniversalTime(), "Maths"); c.StopFocus(midday.AddMinutes(20).ToUniversalTime()); c.Answer(1, midday.ToUniversalTime());
    Check(c.Study.Todos.Count == 2, "partly done stays on it");
    c.StartFocus(0, "Exercise 3, a/b", midday.ToUniversalTime(), "Maths"); c.StopFocus(midday.AddMinutes(20).ToUniversalTime()); c.Answer(0, midday.ToUniversalTime());
    Check(c.Study.Todos.Single().Text == "Read", "and yes ticks it off");
    c.Study.AddTodo("Maths", farthest); Check(c.Study.Todos.Last().Text.Length > 70 && c.Journal.Kind("t").All(r => Records.Valid(r.Key, r.Value)), "the longest one fits, in any script");

    p.Got("exam\nMaths\n2027-01-14", midday);
    var words = new List<string>(); var day = new DateTime(2026, 12, 29, 9, 0, 0, DateTimeKind.Local); c.Focus.EndRest(); c.Tick(1, midday, 0, 0, false, idler, null); c.Present = null;
    var said = new Dictionary<int, string>();
    for (int i = 0; i < 25; i++) { c.Present = null; var s = c.Tick(1, day.AddDays(i), 0, 0, false, idler, null); s += c.Tick(1, day.AddDays(i).AddMinutes(1), 0, 0, false, idler, null); if (s != "") said[i] = s; }
    Check(said.Keys.Min() == 9 && said[9] == "Maths exam in 7 days." && said[15] == "Maths exam tomorrow." && said[16].Contains("Good luck") && said[17].Contains("treat") && said.Keys.Max() == 17, "speaks of an exam in the last week only, once a day, and has a treat afterwards");
    p.Got("exam\nMaths\n", midday); Check(c.Study.Exams.Count == 0, "an exam can be called off");

    // the first of these two was forgotten
    var clockNow = midday.AddDays(40); c = Person(new Dictionary<string, string>(), null); c.StartFocus(0, "", clockNow.ToUniversalTime(), "Maths");
    void Away(double minutes, double idleFrom) { for (double t = 0; t < minutes * 60; t += 10) { clockNow = clockNow.AddSeconds(10); c.Tick(10, clockNow, 0, idleFrom < 0 ? 0 : idleFrom + t, false, idler, null); } }
    Away(30, -1); Away(60, 0); Away(1, -1); c.StopFocus(clockNow.ToUniversalTime());
    Check(c.Last is { Minutes: 91, Until: >= 29 and <= 30 }, "offers the time you last touched the PC");
    c.StoppedThen(); Check(c.Study.Sessions.Single().Minutes is 29 or 30 && c.Last!.Until == 0, "which counts when you say so");
    c.StartFocus(50, "", clockNow.ToUniversalTime(), "Maths"); Away(10, -1); Away(41, 0);
    Check(c.Last is { Minutes: 50, Until: 0 }, "but a countdown that ran out is what it is");
}

// what a server from before all this makes of it, and one that knows
{
    var c = Person(new Dictionary<string, string>(), null, (_, _, letter) =>
    {
        var r = Letter.Read(letter, out _, out _);
        if (r.Any(x => !(x.Key[0] is 's' or 'g' or 'c'))) throw new IOException("the server says 400");
        return Letter.Write("old", 1, r);
    });
    c.Study.Log(30, "", DateTime.UtcNow, DateTime.Today, "Maths"); c.Study.AddTodo("Maths", "Read"); c.Sync.Use("https://cat.example.com/#" + new string('k', 40));
    for (int i = 0; i < 40; i++) { c.Sync.Tick(10, DateTime.Now); c.Sync.Asking?.Wait(); }
    Check(c.Sync.Status.StartsWith("Synced") && !c.Sync.Newer && c.Journal.Unsent && !c.Journal.UnsentTo(false) && c.Sync.Times < 5, "an older server gets what it knows, and the rest waits");
    foreach (string key in new[] { "e/a", "t/a", "x/a", "p/show" })
    {
        string a = key[0] switch { 'e' => "5,30,0,Maths", 't' => "5,0,Maths,Read", 'x' => "5,2027-01-14,Maths", _ => "5,0" }, b = "6" + a.Substring(1), tie = a.Replace("5,", "5,").Replace("Maths", "Moths").Replace("5,0", key == "p/show" ? "5,1" : "5,0");
        if (!Records.Valid(key, a) || Records.Merge(key, a, b) != b || Records.Merge(key, b, a) != b || Records.Merge(key, a, tie) != Records.Merge(key, tie, a)) Check(false, "a change of " + key);
    }
    Check(true, "the last change stays, in whatever order they come");
}

// something soft to hear
for (int kind = 1; kind < Ambience.Kinds.Length; kind++)
{
    var s = Ambience.Round(kind, 100, out int rate); var less = Ambience.Round(kind, 20, out _);
    double Rms(short[] x) => Math.Sqrt(x.Average(v => (double)v * v));
    double step = Enumerable.Range(1, s.Length - 1).Select(i => Math.Abs((double)s[i] - s[i - 1])).OrderBy(v => v).ElementAt((int)(s.Length * .999));
    Check(s.Length > rate * 3 && Rms(s) > 1000 && Rms(less) < Rms(s) / 5 && s.Max() < 32000 && Math.Abs((double)s[0] - s[^1]) <= step * 1.5, Ambience.Kinds[kind] + " goes round without a click");
    File.WriteAllBytes(Path.Combine(outDir, "sound-" + Ambience.Kinds[kind].ToLowerInvariant() + ".wav"), Ambience.Wav(kind, 40));
}
{
    var c = Person(new Dictionary<string, string>(), null); var at = new DateTime(2026, 12, 28, 12, 0, 0, DateTimeKind.Local);
    c.StartFocus(25, "", at.ToUniversalTime()); Check(c.NoiseNow(at) == 0, "is off until you choose one");
    c.Noise = 1; Check(c.NoiseNow(at) == 1, "plays while the timer runs");
    c.Quiet.Mode = QuietTimes.Kind.NoSounds; c.Quiet.From = 11; c.Quiet.Until = 13; Check(c.NoiseNow(at) == 0, "not in quiet times"); c.Quiet.Mode = QuietTimes.Kind.Off;
    c.StopFocus(at.AddMinutes(20).ToUniversalTime()); Check(c.Focus.OnBreak && c.NoiseNow(at) == 0, "nor in the break");
}

// looking after her, which is only for who wants to
{
    var m = new Dictionary<string, string>(); var c = Person(m, null); var cat = Fresh(); cat.Did = c.Did;
    var at = new DateTime(2026, 12, 28, 12, 0, 0, DateTimeKind.Local); var heardHer = new List<string>();
    void Hours(double hours, double idle = 0, bool gone = false) { for (int i = 0; i < hours * 360; i++) { at = at.AddSeconds(10); var s = c.Tick(10, at, 0, idle, gone, cat, null); if (s != null) heardHer.Add(s); } }
    Hours(12); Check(c.Care.Full.All(f => f == 70) && heardHer.Count == 0, "asks for nothing unless you look after her");
    c.Care.On = true; Hours(5, 600); Hours(5, 0, true); Check(c.Care.Full.All(f => f == 70), "nor misses anything while you are away");
    c.StartFocus(170, "", at.ToUniversalTime(), "Maths"); Hours(2.5); Check(c.Care.Full.All(f => f == 70), "or study"); c.StopFocus(at.ToUniversalTime()); heardHer.Clear();
    int bond0 = c.Diary.Points;
    Hours(12); Check(c.Care.Full.All(f => f == 0) && heardHer.Count(s => s.Contains("tummy")) == 1 && heardHer.Count(s => s.Contains("bored")) == 1 && heardHer.Count(s => s.Contains("cuddle")) == 1, "asks once for each thing");
    Check(c.Diary.Points == bond0 && c.Care.Mood(false).StartsWith("Would like"), "and likes you no less");
    Check(Person(m, null).Care is { On: true } still && still.Full.All(f => f == 0), "remembers it after a restart");
    c.Did(Deed.Feasted); c.Did(Deed.Played); for (int i = 0; i < 4; i++) c.Did(Deed.Petted);
    Check(c.Care.Full is [100, 40, 100], "food, play and cuddles help");
    var book2 = new Diary(_ => "", (_, _) => { }, new Journal(null, "x"));
    Check(Enumerable.Range(0, 12).All(d => new[] { true, false }.All(calm => c.Care.Wishes(at.AddDays(d), book2, 0, true, calm) is { Count: 3 } w && w.All(x => !x.Done && x.Of > 0) && w.Select(x => x.Text).Distinct().Count() == 3 && !(calm && w.Any(x => x.Text.Contains("Play"))))), "has three different wishes every day");
}
{
    var c = Person(new Dictionary<string, string>(), null); var at = DateTime.Today.AddHours(12); c.Care.On = true;
    var cat = Fresh(); var heardHer = new List<string>();
    void Wait2() { for (int i = 0; i < 10; i++) { at = at.AddSeconds(1); var s = c.Tick(1, at, 0, 0, false, cat, null); if (s != null) heardHer.Add(s); } }
    Wait2(); for (int i = 0; i < 5; i++) c.Did(Deed.Petted); c.Did(Deed.Ate); c.Did(Deed.Ate); c.Did(Deed.Played); c.Did(Deed.Played); Wait2();
    Check(!c.Granted(at) && c.Collection.Counts.Sum() == 0, "two wishes are not three");
    c.Study.Log(25, "", at.ToUniversalTime(), at.Date); Wait2(); Wait2();
    Check(c.Granted(at) && c.Collection.Counts.Sum() == 1 && c.Present?.What == Toss.Gift && heardHer.Count(s => s.Contains("wishes came true")) == 1, "all three bring a find, once");
    Check(c.Journal.Total("pets") == 5 && c.Journal.Total("treats") == 2 && c.Journal.Total("games") == 2, "and everything you give is counted");
}
{
    var m = new Dictionary<string, string>(); var c = Person(m, null);
    Check(c.New && Person(m, null).New, "a new cat wants to be introduced, also after a restart"); c.Welcomed(); Check(!c.New && !Person(m, null).New, "and only once");
    Check(!Person(new Dictionary<string, string> { ["Born"] = "2026-01-01" }, null).New && !Person(new Dictionary<string, string> { ["Device"] = "abcdefgh" }, null).New && !Person(new Dictionary<string, string> { ["Friendship"] = "70" }, null).New, "one that you know already doesn't");
    var pals = new Buddies(c.Journal); string first1 = pals.Note("gave", "sam-b"), second1 = pals.Note("got", "sam-b"), third1 = pals.Note("gave", "sam-b");
    Check(first1 == null && second1 == null && third1 == "You and Sam-b are pals now!" && pals.Gave("sam-b") == 2 && pals.Got("sam-b") == 1 && pals.Gave("sam") == 0 && pals.GaveAll == 2 && pals.GotAll == 1, "friends grow closer with treats");
    pals.Note("with", "sam-b"); Check(pals.Points("sam-b") == 6 && pals.Step("sam-b") is [3, 15] && c.Journal.Kind("c").All(r => Records.Valid(r.Key, r.Value)), "and more with a session together");
}

// the page with a few weeks of studying in it, to look at in any browser: app.html, and app.html#friends, #stats, #finds, #looks or #settings
{
    byte[] Company(string url, string key, byte[] letter)
    {
        if (!url.EndsWith("/v1/room")) throw new IOException("no answer");
        Friend F(string login, string cat, string look, Hat hat, bool female, int minutes, string subject, int today, int week) => new() { Login = login, Cat = cat, Look = look, Hat = (int)hat, Female = female, Studying = minutes > 0, Started = DateTime.UtcNow.AddMinutes(-minutes), Subject = subject, Today = today, Week = week, MayTreat = true, MayNudge = true };
        return Encoding.ASCII.GetBytes("kittyroom1\nme=matt\nlevel=2\nfinds=24\ngoal=60,1985,\ntogether=abcdefgh1,sam," + DateTime.UtcNow.AddSeconds(95).Ticks + ",50,sam+noor\n" + string.Concat(new[] { F("sam", "Pip", "Ginger", Hat.Winter, true, 72, "Biology", 95, 610), F("noor", "Smokey", "Grey", Hat.None, false, 18, "French", 30, 480), F("alex", "Inky", "Black", Hat.Party, false, 0, "", 130, 390), F("kim", "", "Cream", Hat.Bow, true, 0, "", 0, 75) }.Select(f => "friend=" + f.Text() + "\n")));
    }
    var sample = Person(new Dictionary<string, string>(), null, Company);
    sample.Sync.Use("http://localhost#" + new string('k', 40));
    var fate = new Random(5);
    var today = Study.DayOf(DateTime.Now);
    foreach (string name in new[] { "Maths", "Biology", "French", "History" }) sample.Study.AddSubject(name);
    for (int back = 40; back >= 0; back--)
        for (int i = back == 0 ? 3 : fate.Next(5); i > 0; i--)
        {
            string name = sample.Study.Subjects[fate.Next(4)];
            sample.Study.Tell(sample.Study.Log(15 + fate.Next(60), "Chapter " + fate.Next(1, 9), today.AddDays(-back).AddHours(8 + i * 2).ToUniversalTime(), today.AddDays(-back), name), (Outcome)fate.Next(4));
            sample.Collection.Find(today, false);
        }
    sample.Study.SetExam("Maths", DateTime.Today.AddDays(12)); sample.Study.AddTodo("Maths", "Past exam 2023"); sample.Study.AddTodo("Maths", "Exercises 4 to 9"); sample.Study.AddTodo("French", "Learn unit 6");
    sample.StartFocus(0, "Past exam 2024", DateTime.UtcNow.AddMinutes(-42), "Maths");
    for (int i = 0; i < 200 && !sample.Room.Open; i++) { sample.Room.Tick(1, DateTime.Now, null, false); System.Threading.Thread.Sleep(5); }
    Check(sample.Room.Friends.Count == 4, "has company in the sample");
    sample.Shop.Buy(Shop.Items[1]); sample.Shop.Buy(Shop.Items[5]); sample.Shop.Buy(Shop.Items[9]); sample.Shop.Use(Shop.Items[5]);
    sample.Welcomed(); sample.Care.On = true;
    for (int i = 0; i < 46; i++) sample.Did(i % 3 == 0 ? Deed.Ate : i % 3 == 1 ? Deed.Petted : Deed.Played);
    foreach (var (who, gave, got, with) in new[] { ("sam", 9, 7, 5), ("noor", 4, 6, 1), ("alex", 2, 1, 0) })
    { for (int i = 0; i < gave; i++) sample.Buddies.Note("gave", who); for (int i = 0; i < got; i++) sample.Buddies.Note("got", who); for (int i = 0; i < with; i++) sample.Buddies.Note("with", who); }
    var show = new Panel(sample, new Home { Name = "Loewie" });
    show.Got("ready", DateTime.UtcNow);
    File.WriteAllText(Path.Combine(outDir, "app.html"), Panel.Page() + "<script>" + string.Concat(show.News(DateTime.Now).Select(n => "kitty." + n + ";")) + "if (location.hash) kitty.show(location.hash.slice(1));</script>");
}

var luck = new Collection(new Journal(null, "x"), new Random(3));
for (int i = 0; i < 1000; i++) luck.Find(local, false);
Check(luck.Counts.Take(6).Min() > 55 && luck.Counts.Skip(10).Take(2).Max() < 50 && luck.Counts.Take(15).Min() > 10, "some finds are rarer than others, and all can be found");
Check(luck.Counts.Skip(12).Take(3).Min() > 50 && luck.Counts.Skip(15).Sum() == 0, "in winter only those of winter");
Check(Enumerable.Range(1, 12).Select(m => Season.Of(new DateTime(2026, m, 1))).SequenceEqual(new[] { 0, 0, 1, 1, 1, 2, 2, 2, 3, 3, 3, 0 }) && Collection.Finds.Length == Collection.AllYear + 4 * Collection.EachSeason, "every season has its own");
{
    var j = new Journal(null, "x"); var box1 = new Collection(j, new Random(1)); var winter = new DateTime(2026, 1, 10);
    void Got(int what, int times) { for (int i = 0; i < times; i++) j.Set("g/" + Journal.NewId(), "2026-01-10," + what); }
    Got(0, 3); Check(box1.Spares == 2 && box1.Swap(winter) == null && box1.Counts[0] == 3, "two spare ones are too few");
    Got(1, 2); int? became = box1.Swap(winter);
    Check(became is >= 2 and < 15 && box1.Counts[0] == 1 && box1.Counts[1] == 1 && box1.Counts[became!.Value] == 1 && box1.Spares == 0, "three of them become something new, and one of each stays");
    for (int i = 0; i < 15; i++) if (box1.Counts[i] == 0) Got(i, 1);
    Got(4, 3); var purse = new Study(_ => "", (_, _) => { }, j); int fish0 = purse.Fish;
    Check(box1.Missing(winter).Count == 0 && box1.Swap(winter) == -1 && purse.Fish == fish0 + 1, "or a golden fish, when nothing is missing");
    Check(box1.Missing(winter.AddMonths(3)).SequenceEqual(new[] { 15, 16, 17 }) && box1.Find(winter.AddMonths(3), true) == 15, "until the next season, and a week that goes as planned brings one of those");
    var j2 = new Journal(null, "y"); foreach (var r in j.Kind("g").Concat(j.Kind("c"))) j2.Set(r.Key, r.Value);
    j.Add("swap4", 5); j2.Add("swap4", 5); foreach (var r in j2.Kind("c").ToList()) j.Set(r.Key, r.Value);
    Check(box1.Counts[4] == 1, "two PCs that swap the same ones never take the last");
}

// a server from before the shop refuses a letter with a hat it doesn't know
{
    var letters = new List<string>(); string knows = "";
    var visit = Person(new Dictionary<string, string>(), null, (url, _, letter) => { if (!url.EndsWith("/v1/room")) throw new IOException("no answer"); letters.Add(Encoding.ASCII.GetString(letter)); return Encoding.ASCII.GetBytes("kittyroom1\nme=matt\nlevel=2\n" + knows); });
    visit.Sync.Use("http://localhost#" + new string('k', 40)); visit.Room.Card = () => Room.CardOf("Pip", false, "Ginger", (int)Hat.Cap);
    void Talk() { int n = letters.Count; for (int i = 0; i < 400 && letters.Count < n + 2; i++) { visit.Room.Tick(5, DateTime.Now, null, false); System.Threading.Thread.Sleep(3); } }
    Talk(); Check(letters.Count > 1 && letters.All(l => l.Contains("card=Pip,0,Ginger,0\n")), "an older server hears of no new hat");
    knows = "hats=9\n"; Talk(); Talk(); Check(letters.Last().Contains("card=Pip,0,Ginger,9\n"), "a newer one does");
}

// no leaderboard, for who doesn't like to be compared
{
    var saved1 = new Dictionary<string, string>(); var c = Person(saved1, null); var p = new Panel(c, new Home());
    Check(c.Room.Leaderboard, "there is a leaderboard"); p.Got("switch\nLeaderboard\n0", DateTime.UtcNow);
    Check(!c.Room.Leaderboard && !Person(saved1, null).Room.Leaderboard && c.Shown, "which can be hidden, also after a restart, and your friends see what they saw");
    p.Got("switch\nLeaderboard\n1", DateTime.UtcNow); Check(Person(saved1, null).Room.Leaderboard, "and shown again");
}

// a postcard
{
    var c = Person(new Dictionary<string, string>(), null); var home = new Home(); var p = new Panel(c, home); var utc1 = DateTime.UtcNow; string png = Picture.Url(art.Render(Pose.Sit, 1, false, Hat.None, 6), 6).Split(',')[1];
    p.Got("postcard\nsave\n" + png, utc1); Check(home.Saved.StartsWith("Study postcard.png\n") && home.Copied == null, "saves a postcard");
    p.Got("postcard\ncopy\n" + png, utc1); Check(home.Copied is { Length: > 1000 }, "or copies it"); home.Copied = null; home.Locked = true;
    foreach (string bad in new[] { "copy\n" + png, "copy\n", "copy\n***", "copy\naGVsbG8gdGhlcmUgeW91", "burn\n" + png, "copy" }) p.Got("postcard\n" + bad, utc1);
    Check(home.Copied == null, "but nothing that isn't a picture");
}

// what the fish are for
{
    var m = new Dictionary<string, string>(); var c = Person(m, null); var home = new Home(); var p = new Panel(c, home); var noon1 = new DateTime(2026, 12, 28, 12, 0, 0, DateTimeKind.Local);
    int Ware(string id) => Array.FindIndex(Shop.Items, i => i.Id == id);
    Check(Shop.Items.Select(i => i.Id).Distinct().Count() == Shop.Items.Length && Shop.Items.All(i => Records.Valid("c/abcdefgh/own" + i.Id, "1")), "everything in the shop has a name of its own");
    p.Got("buy\n" + Ware("blueYarn"), noon1); p.Got("use\n" + Ware("blueYarn"), noon1); p.Got("buy\n99", noon1); p.Got("buy\n-1", noon1); p.Got("hat\n9", noon1);
    Check(CatArt.Yarn == 0 && !c.Shop.Has(Shop.Items[Ware("blueYarn")]) && home.Hat == 0, "nothing is sold without fish");
    c.Study.Log(170, "", noon1.ToUniversalTime(), noon1.Date, "Maths"); c.Study.Log(170, "", noon1.AddHours(3).ToUniversalTime(), noon1.Date, "Maths"); c.Study.Log(170, "", noon1.AddHours(6).ToUniversalTime(), noon1.Date, "Maths"); c.Study.Log(170, "", noon1.AddHours(9).ToUniversalTime(), noon1.Date, "Maths"); Check(c.Study.Fish == 27, "saves up");
    p.Got("buy\n" + Ware("blueYarn"), noon1); p.Got("buy\n" + Ware("blueYarn"), noon1);
    Check(c.Study.Fish == 22 && CatArt.Yarn == 1 && c.Shop.Uses(Shop.Items[Ware("blueYarn")]), "buys once, and uses it at once");
    p.Got("buy\n" + Ware("wreath"), noon1); Check(c.Study.Fish == 2 && home.Hat == 1 + (int)Hat.Wreath && c.Hats[9] != null && c.Hats[10] == null, "a hat is put on");
    p.Got("buy\n" + Ware("goldCushion"), noon1); Check(c.Study.Fish == 2 && CatArt.Cushion == 0, "never for more than there is");
    var again1 = new Companion(n => m.TryGetValue(n, out var v) ? v : "", (n, v) => m[n] = v, _ => throw new IOException(), (_, _, _) => throw new IOException(), null); CatArt.Yarn = 0; again1.Shop.Lay();
    Check(CatArt.Yarn == 1, "is still in use after a restart"); p.Got("use\n0", noon1); Check(CatArt.Yarn == 0, "and the old one stays");
    var plainBed = art.Render(Thing.Bed, 0, S); var colours = Enumerable.Range(0, 5).Select(i => art.Render(Thing.Bed, i, S)).ToArray();
    Check(Enumerable.Range(1, 4).All(i => colours[i].Zip(plainBed, (a, b) => a != b).Count(x => x) is var n && n > 100 && n < plainBed.Count(q => q >> 24 > 0) * .7) , "another cushion changes the cloth and leaves the basket");
    Check(Enumerable.Range(0, 4).Select(i => art.Render(Thing.Yarn, i * CatArt.Around, S)).Select(q => string.Join(",", q)).Distinct().Count() == 4, "yarn comes in four colours");
}

// finishing something, and hours to be proud of
{
    var c = Person(new Dictionary<string, string>(), null); var at = new DateTime(2026, 12, 28, 9, 0, 0, DateTimeKind.Local); var cat = Fresh(); var heardHer = new List<string>(); var poses1 = new HashSet<Pose>(); double far = 0, from1 = cat.X;
    void Go(double seconds) { for (int i = 0; i < seconds * 30; i++) { at = at.AddSeconds(1 / 30.0); var s = c.Tick(1 / 30.0, at, 0, 99, false, cat, null); if (s != null) heardHer.Add(s); cat.Update(1 / 30.0, flat, 2); poses1.Add(cat.Look); far = Math.Max(far, Math.Abs(cat.X - from1)); } }
    c.StartFocus(0, "Chapter 3", at.ToUniversalTime(), "Maths"); at = at.AddMinutes(30); c.StopFocus(at.ToUniversalTime()); c.Present = null; int fish1 = c.Study.Fish; heardHer.Clear(); Go(1); heardHer.Clear(); from1 = cat.X; poses1.Clear();
    c.Answer(0, at.ToUniversalTime()); Go(20);
    Check(c.Study.Fish == fish1 + 1 && heardHer.Single().Contains("You finished \"Chapter 3\"") && c.Last.Reply.Contains("another golden fish"), "finishing what you wanted to earns a fish, and she says so");
    Check(poses1.Contains(Pose.Run) && poses1.Contains(Pose.Happy) && far > 40, "and she runs around for it");
    var calmOne = Fresh(); calmOne.Calm = true; calmOne.Update(.1, flat, 2); double stood1 = calmOne.X; Check(calmOne.Celebrate() && calmOne.Pose == Pose.Happy && calmOne.X == stood1, "a calm cat stays where it is");
    foreach (int reply1 in new[] { 1, 2 }) { c.StartFocus(0, "x", at.ToUniversalTime()); at = at.AddMinutes(20); c.StopFocus(at.ToUniversalTime()); int fish2 = c.Study.Fish; c.Answer(reply1, at.ToUniversalTime()); Check(c.Study.Fish == fish2 && c.Last.Reply != null, "without it there is a kind word"); }
    c.StartFocus(0, "short", at.ToUniversalTime()); at = at.AddMinutes(5); c.StopFocus(at.ToUniversalTime()); int fish3 = c.Study.Fish; c.Answer(0, at.ToUniversalTime()); Check(c.Study.Fish == fish3 && c.Last.Reply.EndsWith("Well done."), "a few minutes earn none");
    c.Study.AddTodo("Maths", "Read"); string todo = c.Study.Todos[0].Id; poses1.Clear(); for (int i = 0; i < 300 && cat.Pose != Pose.Sit; i++) Go(.1); poses1.Clear(); c.Finish(todo); Go(15); Check(c.Study.Todos.Count == 0 && poses1.Contains(Pose.Happy) && c.Study.Fish == fish3, "ticking something off makes her happy too");
}
{
    Check(Study.Milestones(599) == 0 && Study.Milestones(600) == 1 && Study.Milestones(6000) == 4 && Study.Milestones(9000) == 5 && Enumerable.Range(1, 12).All(n => Study.Milestones(Study.Milestone(n) * 60) == n && Study.Milestones(Study.Milestone(n) * 60 - 1) == n - 1), "hours to be proud of never run out");
    var c = Person(new Dictionary<string, string>(), null); var at = new DateTime(2026, 12, 20, 9, 0, 0, DateTimeKind.Local);
    for (int i = 0; i < 3; i++) c.Study.Log(170, "", at.AddHours(i * 4).ToUniversalTime(), at.Date, "Maths"); int fish1 = c.Study.Fish;
    at = at.AddDays(2); c.StartFocus(0, "", at.ToUniversalTime(), "Maths"); c.StopFocus(at.AddMinutes(100).ToUniversalTime());
    Check(c.Study.Fish == fish1 + 4 + Study.Proud && c.Last.Proud.StartsWith("10 hours of studying"), "ten hours bring more fish");
    c.Study.Remove(c.Last.Id, true); Check(c.Study.Fish == fish1 + 4 + Study.Proud, "which stay, whatever you change");
    var j = new Journal(null, "z"); var close = new Diary(_ => "", (_, _) => { }, j); var stay = new Study(_ => "", (_, _) => { }, j); var toldMe = new List<string>(); int d1 = 0;
    for (; j.Total("points") < 2300; d1++) for (int i = 0; i < 20; i++) { var line1 = close.Note(Deed.Played, new DateTime(2026, 1, 1).AddDays(d1)); if (line1 != null) toldMe.Add(line1); }
    Check(close.Bond == 6 && stay.Fish == 30 && toldMe.Count(line1 => line1.Contains("10 golden fish")) == 3 && close.Step is [2250, 3000], "there is always something more after best friends");
}
Check(Enumerable.Range(0, Collection.Finds.Length).All(i => art.Render(Thing.Gift, i, S).Skip((H - S) * W).Any(p => p >> 24 > 100)), "every find lies on the taskbar");
Check(Collection.Line(8, 2) == "Old key \u00d7 2" && Collection.Line(3, 1) == "Acorn" && Collection.Line(3, 0) == "???", "a find you don't have stays a secret");

var glutton = Fresh(); Deed? dish = null; glutton.Did = d => dish = d;
var fishy = new Yarn(700, 900, 0, Toss.Fish); glutton.Toy = fishy;
for (int i = 0; i < 30 * 30; i++) { fishy.Update(1 / 30.0, flat, 2); if (fishy.Done) glutton.Toy = null; glutton.Update(1 / 30.0, flat, 2); }
Check(dish == Deed.Feasted, "eats a golden fish");
var polite = Fresh(); polite.Toy = new Yarn(700, 1032, 0, Toss.Gift, 3);
Check(polite.Toy == null, "leaves what she found for you alone");

string serverFile = Path.Combine(folder, "server.txt");
var store = new Store(serverFile); int calls = 0; string mood = "";
byte[] Post(string url, string key, byte[] letter)
{
    calls++;
    if (url != "https://cat.example.com/v1/sync" || key != new string('k', 40)) throw new IOException("it doesn't know this link");
    if (mood == "down") throw new IOException("no answer");
    var answer = store.Answer(letter);
    if (mood == "lost") throw new IOException("no answer");
    return mood == "login" ? Encoding.ASCII.GetBytes("<html>") : answer;
}
string link = "https://cat.example.com/#" + new string('k', 40);
string? Synced(Companion who) { string? said = null; for (int i = 0; i < 100; i++) { var s = who.Sync.Tick(10, local); if (s != null) said = s; who.Sync.Asking?.Wait(); } return said; }
me = Person(mine, Path.Combine(folder, "a.txt"), Post);
Check(me.Study.Fish == 2 && me.Collection.Counts.Sum() == 2, "the journal survives a restart");
Synced(me);
Check(calls == 0, "talks to no server until she is told to");
foreach (string bad in new[] { "hello", "https://cat.example.com", "http://cat.example.com/#" + new string('k', 40), "https://cat.example.com/#short", "ftp://cat.example.com/#" + new string('k', 40), "http://8.8.8.8/#" + new string('k', 40), "https://cat.example.com/#" + new string('k', 38) + "\"\n" })
    if (me.Sync.Use(bad) == null || me.Sync.Address != "") Check(false, "took the link " + bad);
foreach (string fine in new[] { "http://192.168.1.5:8080", "http://nas:8080", "http://100.100.1.2:8080", "http://server.local", "http://[fd00::1]:8080", "https://example.com/kitty" })
    if (me.Sync.Use(fine + "#" + new string('k', 40)) != null) Check(false, "refused the link " + fine);
Check(true, "only sends the key over https, or at home");
me.Sync.Use(link);
Check(Synced(me)!.StartsWith("Found your server") && me.Sync.Status.StartsWith("Synced") && !me.Journal.Unsent, "finds the server");

var theirs = new Dictionary<string, string>();
var other = Person(theirs, Path.Combine(folder, "b.txt"), Post);
other.Did(Deed.Petted); int pointsBoth = me.Journal.Total("points") + 1;
other.Sync.Use(link); Synced(other); Synced(me);
Check(other.Study.Fish == 2 && other.Collection.Counts.SequenceEqual(me.Collection.Counts) && other.Journal.Total("points") == pointsBoth && me.Journal.Total("points") == pointsBoth, "another PC knows everything too, and friendship adds up");
int soFar = calls; Synced(me);
Check(calls - soFar is > 0 and < 5, "asks only now and then");
bool Same() => me.Journal.Kind("s").Concat(me.Journal.Kind("g")).Concat(me.Journal.Kind("c")).OrderBy(p => p.Key).SequenceEqual(other.Journal.Kind("s").Concat(other.Journal.Kind("g")).Concat(other.Journal.Kind("c")).OrderBy(p => p.Key));
var dice = new Random(11);
for (int i = 0; i < 60; i++)
{
    mood = dice.Next(5) switch { 0 => "down", 1 => "lost", 2 => "login", _ => "" };
    var who = dice.Next(2) == 0 ? me : other;
    switch (dice.Next(4))
    {
        case 0: who.Study.Tell(who.Study.Log(20 + i, "goal " + i, local.ToUniversalTime(), local), (Outcome)dice.Next(4)); break;
        case 1: who.Collection.Find(local, false); break;
        case 2: who.Did(Deed.Petted); who.Study.Feed(); break;
        default: if (who == me) me = Person(mine, Path.Combine(folder, "a.txt"), Post); else other = Person(theirs, Path.Combine(folder, "b.txt"), Post); break;
    }
    if (dice.Next(3) == 0) File.Copy(serverFile, serverFile + ".backup", true);
    if (dice.Next(8) == 0) store = new Store(serverFile);
    if (dice.Next(12) == 0 && File.Exists(serverFile + ".backup")) { File.Copy(serverFile + ".backup", serverFile, true); store = new Store(serverFile); }
    Synced(who);
}
mood = ""; foreach (var who in new[] { me, other, me, other }) { who.Sync.Use(link); Synced(who); }
Check(Same() && !me.Journal.Unsent && !other.Journal.Unsent, "two PCs end up the same, whatever gets lost, restarted or put back from a backup");
File.Delete(serverFile); store = new Store(serverFile);
foreach (var who in new[] { me, other, me }) { who.Sync.Use(link); Synced(who); }
Check(Same() && File.ReadAllLines(serverFile).Length > 10, "an empty server is filled again");
foreach (string rude in new[] { "", "GET", "kitty1 - 0\nx/1=2\n", "kitty1 - 0\nc/a/b=-1\n", "kitty1 - 0\ns/1=1,999,2026-12-28,0,\n", "kitty1 - 0\n../x=1\n" })
    try { store.Answer(Encoding.ASCII.GetBytes(rude)); Check(false, "the server took " + rude); } catch (FormatException) { }
Check(true, "the server takes nothing but records");
File.AppendAllText(Path.Combine(folder, "a.txt"), "*g/half=2026-1");
var torn = new Journal(Path.Combine(folder, "a.txt"), "x"); torn.Add("points", 1);
Check(new Journal(Path.Combine(folder, "a.txt"), "x").Total("points") == me.Journal.Total("points") + 1, "half a line at the end does no harm");
Directory.Delete(folder, true);

// --- a disk that is full or a file that is locked must cost nothing
{
    string safe = Directory.CreateTempSubdirectory("kitty").FullName, at = Path.Combine(safe, "her", "journal.txt");
    string[] Kept() => new Study(_ => "", (_, _) => { }, new Journal(at, "x")).Sessions.Select(s => s.Subject).ToArray();
    void Did(Journal j, string what) => new Study(_ => "", (_, _) => { }, j).Log(25, "", new DateTime(2026, 12, 29, 10, 0, 0, DateTimeKind.Utc).AddHours(j.Version), new DateTime(2026, 12, 29), what);
    // A file where her folder should be, or a folder where the file should be: nothing can be read or written, on any system.
    void Block() { Directory.Move(Path.Combine(safe, "her"), Path.Combine(safe, "away")); File.WriteAllText(Path.Combine(safe, "her"), ""); }
    void Free() { File.Delete(Path.Combine(safe, "her")); Directory.Move(Path.Combine(safe, "away"), Path.Combine(safe, "her")); }
    string TickFor(Journal j, double seconds) { string said = null; for (double t = 0; t < seconds; t += .1) said = j.Tick(.1) ?? said; return said; }

    var j = new Journal(at, "x"); Did(j, "Before");
    Block(); Did(j, "During");
    Check(TickFor(j, 20) == null, "says nothing about a file that is only locked for a moment");
    Check(TickFor(j, 20)?.StartsWith("I can't save") == true && TickFor(j, 300) == null, "says once that it can't save");
    Free();
    Check(TickFor(j, 11) == "Everything is saved again." && Kept().SequenceEqual(new[] { "Before", "During" }), "keeps trying, and loses nothing");
    Did(j, "After");
    Check(Kept().SequenceEqual(new[] { "Before", "During", "After" }) && TickFor(j, 60) == null, "and goes on as before");

    Block(); Did(j, "Late"); Free(); Did(j, "Later");
    Check(Kept().SequenceEqual(new[] { "Before", "During", "After", "Late", "Later" }), "the next change brings along what is behind");

    Block();
    var blind = new Journal(at, "x"); Did(blind, "Blind");
    Free(); TickFor(blind, 11);
    Check(Kept().Length == 6 && new Study(_ => "", (_, _) => { }, blind).Sessions.Count == 6, "a journal that can't be read at the start is read later, and never written over");

    string text = Path.Combine(safe, "settings.txt");
    var set = new SettingsFile(text); set.Set("Name", "Loewie"); set.Set("Goal", "a=b\nc");
    Check(!set.Unreadable && new SettingsFile(text).Get("Name") == "Loewie" && new SettingsFile(text).Get("Goal") == "a=b c", "a Mac remembers the settings");
    Directory.CreateDirectory(text + ".new"); set.Set("Name", "Luna"); Directory.Delete(text + ".new");
    Check(new SettingsFile(text).Get("Name") == "Loewie", "a setting that can't be written waits"); set.Retry();
    Check(new SettingsFile(text).Get("Name") == "Luna", "and is written later");
    if (!OperatingSystem.IsWindows() && Environment.UserName != "root")
    {
        File.SetUnixFileMode(text, UnixFileMode.None);
        var locked = new SettingsFile(text); locked.Set("Name", "Nobody"); locked.Retry();
        File.SetUnixFileMode(text, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        Check(locked.Unreadable && locked.Get("Name") == "Nobody" && new SettingsFile(text).Get("Name") == "Luna", "settings that can't be read are never written over");
    }
    Directory.Delete(safe, true);
}

// --- she costs little while she rests
{
    Check(Pace.Windows(false, true, true, true) == 1 && Pace.Windows(true, false, true, true) == 0 && Pace.Windows(true, true, false, false) < .1 && Pace.Windows(true, false, true, false) == .25, "looks at the windows often only when it matters");
    var lazy = new CatBrain(new Random(5)) { X = 300, Feet = 1032 };
    int ticks = 0, looks = 0; double since = 0;
    for (; ticks < 3600 * 30; ticks++)
    {
        since += 1 / 30.0;
        if (since < Pace.Resting && lazy.Still) continue;
        lazy.Update(Math.Min(Pace.LongestStep, since), Floor(1032), 2); since = 0; looks++;
        if (lazy.Feet != 1032 || lazy.X < 0 || lazy.X > 1816) Check(false, "left the taskbar while taking it slowly");
    }
    Check(looks < ticks * 2 / 3, $"takes it slowly while she rests ({100 * looks / ticks}% of the ticks)");
    // She rides along with a window that is dragged, although she was sitting still.
    var top = new CatBrain(new Random(5)) { X = 400, Feet = 500 };
    List<Ledge> Desk(int x) => new() { new Ledge(-1, 0, 1920, 1032), new Ledge(9, x, x + 800, 500, x, x + 800, 900) };
    top.Update(1 / 30.0, Desk(100), 2); double perchX = top.X;
    Check(top.OnWindow && top.Still && !top.InAir, "knows that she is on a window");
    top.Update(1 / 30.0, Desk(160), 2);
    Check(top.X == perchX + 60, "and rides along with it");
}

// --- an alert on a phone when the time is up
{
    string house = Directory.CreateTempSubdirectory("kitty").FullName;
    var people = new People(house); people.Add("sam"); people.Add("alex");
    using var bells = new Bells(house); var rooms = new Rooms(house, people, bells);
    const string Home = "https://web.push.apple.com/abc,=d", Second = "https://fcm.googleapis.com/fcm/send/x";
    var t0 = new DateTime(2026, 12, 29, 10, 0, 0, DateTimeKind.Utc); var at = t0;
    void Dial(string who, params string[] words) => rooms.Phone(who, words, 60, at);
    int Go(double minutes) { int before = bells.Rung.Count; for (int i = 0; i < minutes * 60; i++) { at = at.AddSeconds(1); rooms.Ring(at); } return bells.Rung.Count - before; }
    Dial("sam", "alert", Home); Dial("sam", "start", "25", "Maths");
    Check(Go(24.9) == 0 && Go(.2) == 1 && bells.Rung[^1] == Home, "rings your phone when the time is up"); Check(Go(10) == 0, "once");
    Dial("sam", "alert", Home); Dial("sam", "alert", Second); Dial("sam", "start", "5", ""); rooms = new Rooms(house, people, bells);
    Check(Go(6) == 2, "each of your phones once, also when the server restarts");
    Dial("sam", "start", "5", ""); Go(2); Dial("sam", "stop"); Check(Go(6) == 0, "not when you stopped before");
    Dial("sam", "start", "0", ""); Check(Go(200) == 0, "nor for a stopwatch");
    Dial("sam", "start", "5", ""); at = at.AddMinutes(30); Check(Go(5) == 0, "nor long after, when the server was off");
    Dial("alex", "start", "5", ""); Check(Go(6) == 0, "and nobody who did not ask");
    void Pc(string id, bool ended, DateTime start) => rooms.Answer("sam", Encoding.ASCII.GetBytes("kittyroom1 2026-12-29\ntimer=" + new TimerState { Turn = 99 + id[^1], Id = id, Started = start, Seen = at, Length = 5, Ended = ended }), at);
    var began = at; Pc("desktop1", false, began); Go(4); Pc("desktop1", false, began); Check(Go(2) == 2, "also for a countdown on a PC");
    began = at; Pc("desktop2", false, began); Go(3); Pc("desktop2", true, began); Check(Go(4) == 0, "that was not stopped there");
    bells.Gone.Add(Second); Dial("sam", "start", "5", ""); Go(6); bells.Rung.Clear(); Dial("sam", "start", "5", ""); Go(6);
    Check(bells.Rung.Count == 1 && bells.Rung[0] == Home, "forgets a phone that is gone");
    Dial("sam", "quiet", Home); Dial("sam", "start", "5", ""); Check(Go(6) == 0, "stops when you switch it off");
    Dial("sam", "alert", Home); people.Add("sam"); Dial("sam", "start", "5", ""); Check(Go(6) == 0, "and when your link is replaced");
    foreach (string bad in new[] { "http://web.push.apple.com/x", "https://192.168.1.1/", "https://push.apple.com.example.com/x", "https://fcm.googleapis.com:8443/x", "https://a@fcm.googleapis.com/x", "file:///etc/passwd", "", "https://fcm.googleapis.com/" + new string('x', 1000) })
        try { Dial("sam", "alert", bad); Check(false, "took a bad address: " + bad); } catch (FormatException) { }
    Check(new Alerts(house, null).PublicKey == bells.PublicKey, "keeps its own key");

    // the letter itself, as a push service gets it
    var door = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0); door.Start();
    string url = $"http://127.0.0.1:{((System.Net.IPEndPoint)door.LocalEndpoint).Port}";
    (bool Lives, string Letter) Knock(string reply)
    {
        using var real = new Alerts(house, url + "/"); var ring = real.Ring(url + "/phone");
        using var guest = door.AcceptTcpClient(); using var stream = guest.GetStream(); var text = new StringBuilder(); var part = new byte[4096];
        while (!text.ToString().Contains("\r\n\r\n")) { int n = stream.Read(part); if (n == 0) break; text.Append(Encoding.ASCII.GetString(part, 0, n)); }
        stream.Write(Encoding.ASCII.GetBytes($"HTTP/1.1 {reply}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n")); return (ring.Result, text.ToString());
    }
    static byte[] Bytes(string s) => Convert.FromBase64String(s.Replace('-', '+').Replace('_', '/').PadRight((s.Length + 3) / 4 * 4, '='));
    var (lives, letter) = Knock("201 Created");
    var m = System.Text.RegularExpressions.Regex.Match(letter, @"Authorization: vapid t=([\w-]+)\.([\w-]+)\.([\w-]+), k=([\w-]+)");
    var q = Bytes(m.Groups[4].Value);
    using var lock1 = System.Security.Cryptography.ECDsa.Create(new System.Security.Cryptography.ECParameters { Curve = System.Security.Cryptography.ECCurve.NamedCurves.nistP256, Q = new() { X = q[1..33], Y = q[33..] } });
    string claims = Encoding.UTF8.GetString(Bytes(m.Groups[2].Value));
    Check(lives && q.Length == 65 && q[0] == 4 && lock1.VerifyData(Encoding.ASCII.GetBytes(m.Groups[1].Value + "." + m.Groups[2].Value), Bytes(m.Groups[3].Value), System.Security.Cryptography.HashAlgorithmName.SHA256), "signs the alert, so that only this server can ring");
    Check(letter.StartsWith("POST /phone ") && letter.Contains("TTL: 600") && letter.Contains("Content-Length: 0") && claims.Contains($"\"aud\":\"{url}\"") && !letter.Contains("sam") && !claims.Contains("sam"), "and says nothing about you in it");
    Check(!Knock("410 Gone").Lives && Knock("500 Oops").Lives, "knows a phone that is gone from a service that is down");
    door.Stop(); Directory.Delete(house, true);
}

// --- one timer on all your PCs, and other people
{
    string house = Directory.CreateTempSubdirectory("kitty").FullName;
    var people = new People(house);
    var rooms = new Rooms(house, people);
    string sam = people.Add("sam"), alex = people.Add("alex");
    var gate = new System.Threading.ManualResetEventSlim(true);        // closed: answers from the room are held up
    var unplugged = new HashSet<string>(); bool ancient = false;
    Func<string, string, byte[], byte[]> Line(string pc) => (url, key, letter) =>
    {
        if (unplugged.Contains(pc)) throw new IOException("no answer");
        string who = people.NameOf(key) ?? throw new IOException("it doesn't know this link");
        if (url.EndsWith("/v1/sync")) return people.StoreOf(who).Answer(letter);
        if (ancient) throw new IOException(Room.NothingThere);
        var answer = rooms.Answer(who, letter, local.ToUniversalTime());
        gate.Wait(); return answer;
    };
    var memory = new Dictionary<string, Dictionary<string, string>>();
    var heard = new Dictionary<Companion, List<string>>();
    Companion Pc(string pc, string key)
    {
        if (!memory.TryGetValue(pc, out var m)) memory[pc] = m = new();
        var c = Person(m, Path.Combine(house, pc + ".journal"), Line(pc));
        c.Room.Card = () => Room.CardOf(pc + "'s cat", false, "Ginger", 3);
        c.Sync.Use("https://cat.example.com/#" + key);
        heard[c] = new();
        return c;
    }
    int sitting = 0;            // seconds nobody touched the PCs
    void Live(double minutes, params Companion[] on)
    {
        for (int i = 0; i < minutes * 12; i++)
        {
            local = local.AddSeconds(5);
            foreach (var c in on)
            {
                var said = c.Tick(5, local, 0, sitting, false, idler, null); if (said != null) heard[c].Add(said);
                if (gate.IsSet) { c.Room.Asking?.Wait(); c.Sync.Asking?.Wait(); }           // however slow this machine is
            }
        }
    }
    DateTime Utc() => local.ToUniversalTime();
    local = new DateTime(2026, 12, 29, 10, 0, 0, DateTimeKind.Local);
    Companion a = Pc("desk", sam), b = Pc("laptop", sam), friend = Pc("alex", alex);
    Live(1, a, b, friend);
    a.StartFocus(0, "a secret, 100%", Utc(), "Maths");
    Live(1, a, b, friend);
    Check(b.Focus.Running && b.Focus.Open && b.Focus.Subject == "Maths" && b.Focus.Goal == "a secret, 100%" && b.Focus.Started == a.Focus.Started, "a timer runs on all your PCs");
    var seen1 = friend.Room.Friends.Single();
    Check(seen1 is { Login: "sam", Name: "Sam", Cat: "desk's cat" or "laptop's cat", Look: "Ginger", Hat: 3, Studying: true, Subject: "Maths" } && friend.Room.Visiting(Utc()).Count == 1, "and a friend sees you study");
    Check(!File.ReadAllText(Path.Combine(house, "people", "alex.room")).Contains("secret") && !Encoding.ASCII.GetString(rooms.Answer("alex", Encoding.ASCII.GetBytes("kittyroom1 2026-12-29\n"), Utc())).Contains("secret"), "but never what you want to finish");
    Live(30, a, b, friend);
    b.StopFocus(Utc());
    Live(2, a, b, friend);
    Check(!a.Focus.Running && a.Question == null && a.Study.Sessions.Count == 1 && b.Study.Sessions.Count == 1 && a.Study.Fish == 1 && a.Collection.Counts.Sum() == 1, "you can stop it on another one, and it counts once");
    Check(friend.Room.Friends[0] is { Studying: false, Today: 31, Week: 31 } && friend.Room.Visiting(Utc()).Count == 0, "your friend sees what it came to");
    Live(5, a, b, friend); Check(a.Study.Sessions.Count == 1, "also later on");

    int points = a.Journal.Total("points");
    a.StartFocus(25, "chapter 4", Utc(), "French");
    Live(27, a, b, friend);
    Check(!a.Focus.Running && !b.Focus.Running && a.Study.Sessions.Count == 2 && b.Study.Sessions.Count == 2 && a.Collection.Counts.Sum() == 2 && b.Collection.Counts.SequenceEqual(a.Collection.Counts) && a.Journal.Total("points") == points + 3, "a countdown that ends on two PCs is one session, one find and one step in friendship");
    Check(a.Question != null && b.Question != null, "both ask how it went");
    a.Answer(0, Utc()); Live(6, a, b, friend);
    Check(b.Question?.StartsWith("Did you finish") != true && b.Study.Sessions[1].Outcome == Outcome.Done, "until one of them knows");
    b.StopFocus(Utc()); Live(6, a, b, friend);

    a.StartFocus(0, "", Utc(), "Maths"); Live(5, a, b);
    Live(60, b); Live(1, a, b);                                         // the desk PC slept for an hour
    Check(a.Focus.Running && b.Focus.Running && a.Study.Sessions.Count == 2, "it goes on while one of them sleeps");
    a.StopFocus(Utc()); Live(6, a, b);
    Check(a.Study.Sessions.Last().Minutes == 66 && b.Study.Sessions.Count == 3, "and all of it counts");
    a.StartFocus(0, "", Utc(), "Maths"); Live(20, a, b); local = local.AddHours(5); Live(6, a, b);
    Check(!a.Focus.Running && !b.Focus.Running && a.Study.Sessions.Last().Minutes is 19 or 20 && a.Study.Sessions.Count == 4 && b.Study.Sessions.Count == 4, "but not when both do");
    b.StartFocus(0, "", Utc(), "History"); Live(3, a, b); Live(20, b); b.StopFocus(Utc()); Live(1, b);
    b.StartFocus(0, "", Utc(), "Maths"); Live(10, b); unplugged.Add("desk"); Live(1, a, b);
    Check(a.Focus.Subject == "History" && a.Study.Sessions.Count == 4, "after a sleep it waits a while for the network");
    unplugged.Clear(); Live(6, a, b);
    Check(a.Focus.Subject == "Maths" && a.Study.Sessions.Count == 5 && a.Study.Sessions.Last() is { Subject: "History", Minutes: 23 }, "and then goes along with what you did meanwhile");
    b.StopFocus(Utc()); Live(6, a, b);

    unplugged.Add("desk"); unplugged.Add("laptop");
    int kept1 = a.Study.Sessions.Count;
    a.StartFocus(0, "", Utc(), "Maths"); Live(10, a, b); b.StartFocus(0, "", Utc(), "French"); Live(10, a, b);
    unplugged.Clear(); Live(8, a, b);
    Check(a.Focus.Subject == "French" && b.Focus.Subject == "French" && a.Study.Sessions.Count == kept1 + 1 && a.Study.Sessions.Last() is { Subject: "Maths", Minutes: 10 }, "two that began apart both count, and the last one goes on");
    a = Pc("desk", sam); rooms = new Rooms(house, people); Live(2, a, b, friend);
    Check(a.Focus.Running && a.Focus.Subject == "French" && friend.Room.Friends[0].Subject == "French", "whoever restarts, it stays");

    // treats and nudges
    heard[a].Clear(); a.Present = null; b.Present = null;
    friend.Room.Give("sam", false); friend.Room.Give("sam", false); friend.Room.Give("sam", true); friend.Room.Give("nobody", false);
    Live(2, a, b, friend);
    Check(a.Present == null && !heard[a].Any(s => s.Contains("treat")) && a.Room.Gifts.Count == 1 && !friend.Room.Friends[0].MayTreat, "a treat waits until you are done, and there is one at a time");
    sitting = 300; a.StopFocus(Utc()); a.Present = null; Live(2, a, b, friend);
    Check(a.Present?.What != Toss.Treat, "and until you are there");
    sitting = 0; Live(1, a, friend);
    a.Present = null; Live(1, a, friend);
    Check(heard[a].Count(s => s.Contains("Alex sent a treat!")) == 1, "then your cat gets it");
    Check(a.Buddies.Got("alex") == 1 && b.Buddies.Got("alex") == 0, "and it is counted where it arrived");
    b.Present = null; heard[b].Clear(); Live(2, a, b, friend);
    Check(!heard[b].Any(s => s.Contains("treat")), "only once");
    Live(11, a, b, friend); friend.Room.Give("sam", false); Live(1, friend);
    heard[a].Clear(); heard[b].Clear(); a.Present = b.Present = null;
    sitting = 300; Live(1, b); gate.Reset(); Live(2, b); System.Threading.Thread.Sleep(300);      // b has asked, and nobody is there
    var held = b.Room.Asking; Check(held != null && !held.IsCompleted, "an answer is held up");
    sitting = 0; local = local.AddSeconds(5); gate.Set(); Live(2, a); held.Wait();
    b.Present = null; Live(3, b, a);
    Check(heard[a].Count(s => s.Contains("treat")) == 1 && !heard[b].Any(s => s.Contains("treat")), "and an old answer brings nothing you had already");
    a.Present = null;
    friend.Room.Give("sam", true); Live(1, a, friend);
    Check(heard[a].Any(s => s.Contains("Alex wonders if you feel like studying.")) && idler.Pose == Pose.Meow, "a nudge is a meow");
    heard[a].Clear(); friend.Room.Give("sam", true); Live(30, a, friend); friend.Room.Give("sam", true); Live(1, a, friend);
    Check(heard[a].Count(s => s.Contains("wonders")) == 0, "once an hour at most");
    Live(31, a, friend); Check(friend.Room.Friends[0].MayNudge && friend.Room.Friends[0].MayTreat, "after that you can again");
    Check(heard[friend].Count(s => s.Contains("You share your server with Sam.")) == 1, "says once that you see each other");

    // a find for a friend
    {
        void Has(Companion who, int find, int times) { for (int i = 0; i < times; i++) who.Journal.Set("g/" + Journal.NewId(), "2026-12-01," + find); }
        int N(Companion who, int find) => who.Collection.Counts[find];
        Has(friend, 3, 3); Has(friend, 20, 1); Live(6, a, b, friend); int acorns = N(a, 3); heard[a].Clear(); heard[friend].Clear(); a.Present = null;
        Check(friend.Room.Finds == Collection.Finds.Length && friend.GiveFind("nobody", 3) == null && friend.GiveFind("sam", 99) == null && friend.GiveFind("sam", 20).Contains("only one") && friend.GiveFind("sam", 5).Contains("only one"), "the last of something is never given away");
        Check(friend.GiveFind("sam", 3) == "Sam gets an acorn in the next break." && N(friend, 3) == 3, "gives an acorn, and keeps it until it is there");
        Live(1, friend); Check(N(friend, 3) == 2 && !friend.Room.Friends[0].MayTreat && friend.GiveFind("sam", 3).Contains("few minutes"), "then it is gone, and one gift at a time");
        Live(1, a); Check(heard[a].Any(s => s.Contains("Alex sent you an acorn!")) && a.Present == (Toss.Gift, 3) && N(a, 3) == acorns + 1, "your friend's cat brings it");
        a.Present = null; b.Present = null; heard[b].Clear(); Live(12, a, b, friend);
        Check(N(a, 3) == acorns + 1 && N(b, 3) == acorns + 1 && N(friend, 3) == 2 && !heard[b].Any(s => s.Contains("acorn")), "once, on all your PCs");
        // the answer gets lost on the way
        string gone1 = "abcdef0123456789"; byte[] Gives(string id, string what) => rooms.Answer("alex", Encoding.ASCII.GetBytes("kittyroom1 2026-12-29\ngive=" + id + ",sam," + what + "\n"), Utc());
        Check(Encoding.ASCII.GetString(Gives(gone1, "5")).Contains("\ngave=" + gone1) && Encoding.ASCII.GetString(Gives(gone1, "5")).Contains("\ngave=" + gone1), "asked twice, it says so twice");
        Check(people.StoreOf("sam").Get("g/" + gone1) == "2026-12-29,3" && people.StoreOf("alex").Get("c/" + gone1 + "/swap3") == "1", "and has given it once");
        Check(!Encoding.ASCII.GetString(Gives("abcdef0123456780", "5")).Contains("gave="), "too soon after the last one it is not taken");
        rooms = new Rooms(house, people); Live(12, a, b, friend); Check(N(a, 3) == acorns + 2 && N(friend, 3) == 1, "also when the server restarts");
        // refused: another PC of yours was first
        Has(friend, 7, 2); Live(1, friend); heard[friend].Clear(); Check(friend.GiveFind("sam", 7) != null, "wants to give a marble");
        Gives("abcdef0123456781", "0"); Live(1, friend);
        Check(N(friend, 7) >= 2 && heard[friend].Any(s => s.Contains("Sam can't get a marble right now, so it stays here.")), "what can't be given stays");
        // the server is suddenly an older one, which refuses what it doesn't know
        Live(11, a, friend); int marbles = N(friend, 7); friend.GiveFind("sam", 7); unplugged.Add("alex"); Live(2, friend); Check(N(friend, 7) == marbles, "without an answer it is still here"); unplugged.Clear(); Live(12, a, b, friend);
        Check(N(friend, 7) == marbles - 1, "and arrives once the server is back");
        try { Gives("abcdef0123456782", "26"); Check(false, "the room took a find there isn't"); } catch (FormatException) { }
        a.Present = b.Present = null; Live(12, a, b, friend); a.Present = b.Present = null;
    }

    foreach (string rude in new[] { "", "kittyroom1", "kittyroom1 x", "kittyroom1 2026-12-29\ncard=1", "kittyroom1 2026-12-29\ncard=a,0,b,99", "kittyroom1 2026-12-29\ntimer=1,2,3", "kittyroom1 2026-12-29\ngive=../x,sam,0", "kittyroom1 2026-12-29\ncard=" + new string('a', 70000) })
        try { rooms.Answer("alex", Encoding.ASCII.GetBytes(rude), Utc()); Check(false, "the room took " + rude); } catch (FormatException) { }
    foreach (string line in new[] { "a", ",,,,,,,,,,,,", "sam,x,0,,99999999999,1,1,1,x,1,1,1,1" }) if (Friend.Read(line) != null) Check(false, "a friend made of " + line);
    Check(true, "nonsense doesn't get in");
    people.Remove("sam"); Live(1, a, friend);
    Check(friend.Room.Friends.Count == 0 && a.Room.Trouble != null, "somebody whose link stops is gone");
    people.Add("sam"); ancient = true; friend.Room.Watched = true; Live(2, friend);
    Check(!friend.Room.Open && friend.Room.Trouble.Contains("update") && friend.Sync.Status.StartsWith("Synced"), "an older server still syncs, and she says why there are no friends");
    friend.StartFocus(0, "", Utc(), "Maths"); Live(20, friend); local = local.AddHours(2); Live(1, friend);
    Check(!friend.Focus.Running && friend.Study.Sessions.Single().Minutes is 19 or 20, "and the timer works as it did");
    ancient = false;

    // rounds, on two PCs
    string robin = people.Add("robin"), jo = people.Add("jo");
    a = Pc("r1", robin); b = Pc("r2", robin); friend = Pc("jo", jo); Live(2, a, b, friend);
    var begun = local;
    a.StartRounds(Rounds.Make(3, 25, 5, 15), "read", Utc(), "Maths"); Live(10, a, b);
    Check(b.Focus.Plan is { Round: 1, Of: 3 }, "rounds are known on your other PC");
    Live(16, a, b); Check(a.Focus.OnBreak && b.Focus.OnBreak && a.Focus.RestEnds == b.Focus.RestEnds && a.Question == null && b.Focus.More, "a break comes by itself, and nobody asks in between");
    Live(6, a, b); Check(a.Focus.Running && b.Focus.Running && a.Focus.Shared.Id == b.Focus.Shared.Id && a.Focus.Started == b.Focus.Started && a.Focus.Plan is { Round: 2 } && a.Focus.Goal == "read" && b.Study.Sessions.Count == 1, "and so does the next round, the same one on both");
    Live(24, a, b); Check(b.Focus.OnBreak, "then another break"); b.EndBreak(Utc()); Live(1, a, b);
    Check(a.Focus.Running && a.Focus.Plan is { Round: 3 } && a.Focus.Started == b.Focus.Started, "which you can skip");
    a = Pc("r1", robin); Live(26, a, b);
    Check(a.Study.Sessions.Count == 3 && b.Study.Sessions.Count == 3 && a.Focus.OnBreak && !a.Focus.More && a.Focus.MinutesLeft(Utc()) >= 13 && a.Question != null, "the last break is longer, also after a restart, and then she asks");
    a.Answer(0, Utc()); Live(16, a, b); Check(!a.Focus.OnBreak && !b.Focus.OnBreak && a.Question == "Ready for another round?", "and that was all of them");
    a.Answer(1, Utc()); a.StartRounds(Rounds.Make(4, 25, 5, 15), "", Utc(), "Maths"); Live(26, a, b); b.StopRounds(); Live(8, a, b);
    Check(!a.Focus.Running && !b.Focus.Running && !a.Focus.OnBreak && a.Study.Sessions.Count == 4, "stopping in a break stops it everywhere");
    a.StartRounds(Rounds.Make(4, 25, 5, 15), "", Utc(), "Maths"); Live(20, a, b); a.StopFocus(Utc()); Live(12, a, b); Check(!a.Focus.Running && !b.Focus.Running, "and so does stopping in a round");
    a.StartRounds(Rounds.Make(4, 25, 5, 15), "", Utc(), "Maths"); Live(26, a, b); int rounds1 = a.Study.Sessions.Count; local = local.AddHours(3); Live(8, a, b);
    Check(!a.Focus.Running && !b.Focus.Running && a.Study.Sessions.Count == rounds1, "a PC that slept through the break doesn't go on by itself");
    a.Focus.EndRest(); b.Focus.EndRest(); Live(1, a, b);

    // together
    heard[friend].Clear(); a.StudyTogether(50, "Maths"); Live(1, a, b, friend);
    Check(a.Focus.Running && a.Focus.Length == 50 && a.Focus.Started > Utc() && heard[friend].Any(s => s.Contains("Robin is about to study for 50 minutes")) && friend.Question == "Study with Robin for 50 minutes?", "asks your friends to study with you");
    friend.Answer(0, Utc()); Live(3, a, b, friend);
    Check(friend.Focus.Running && Math.Abs((friend.Focus.Started - a.Focus.Started).TotalSeconds) < 1 && a.Room.Friends.Single(f => f.Login == "jo").Together && a.Room.Parties.Single().Who.Count == 2, "and who joins has the same countdown");
    Live(50, a, b, friend); Check(a.Focus.OnBreak && friend.Focus.OnBreak && a.Focus.RestEnds == friend.Focus.RestEnds, "and the same break");
    foreach (var c in new[] { a, b, friend }) c.Focus.EndRest(); Live(2, a, b, friend);
    a.StudyTogether(25, ""); Live(12, a, friend); friend.JoinParty(a.Room.Parties.Single().Id, "French", Utc()); Live(1, a, friend);
    Check(friend.Focus.Length is 14 or 15 && Math.Abs((friend.Focus.Started.AddMinutes(friend.Focus.Length) - a.Focus.Started.AddMinutes(25)).TotalSeconds) < 1, "somebody who is late stops at the same time");
    friend.StopFocus(Utc()); Live(1, a, friend); Check(a.Focus.Running && !a.Room.Parties.Single().Who.Contains("jo"), "and anybody can leave early"); a.StopFocus(Utc()); Live(2, a, b, friend);

    // unseen
    a.Shown = false; Live(1, a, b, friend); a.StartFocus(0, "", Utc(), "Maths"); Live(6, a, b, friend);
    var unseen = friend.Room.Friends.Single(f => f.Login == "robin");
    Check(unseen is { Studying: false, Subject: "", Today: 0, Week: 0 } && b.Focus.Running && !b.Shown, "friends don't see you study when you don't want it, and your own PCs do");
    string raw = Encoding.ASCII.GetString(rooms.Answer("jo", Encoding.ASCII.GetBytes("kittyroom1 " + Records.Day(Study.DayOf(local)) + "\n"), Utc()));
    Check(raw.Contains("friend=robin") && !raw.Contains("Maths"), "not even an older cat is told");
    b.Shown = true; Live(6, a, b, friend); Check(friend.Room.Friends.Single(f => f.Login == "robin").Studying && a.Shown, "until you do");
    a.StopFocus(Utc()); Live(2, a, b, friend);

    // a goal for everybody
    Live(6, a, b, friend);
    int before1 = friend.Collection.Counts.Sum(), week1 = people.Names.ToList().Sum(n => people.StoreOf(n).Minutes(Study.DayOf(local)).Week);
    friend.Room.SetGoal(week1 / 60 + 2); Live(1, a, friend); Check(a.Room.Goal == week1 / 60 + 2 && a.Room.GoalMinutes >= week1 && friend.Collection.Counts.Sum() == before1, "a goal for the week is the same for everybody");
    foreach (var c in new[] { a, b, friend }) { c.Focus.EndRest(); c.Present = null; heard[c].Clear(); }
    a.Study.Log(130, "", Utc().AddHours(-3), Study.DayOf(local), "Maths"); a.Sync.Hurry(0); for (int i = 0; i < 8; i++) { a.Present = b.Present = friend.Present = null; Live(1, a, b, friend); }
    string prize = "g/" + Rounds.Name("goal " + Records.Day(Study.DayOf(local).AddDays(-(((int)Study.DayOf(local).DayOfWeek + 6) % 7))));
    Check(a.Journal.Get(prize) != null && a.Journal.Get(prize) == friend.Journal.Get(prize) && friend.Collection.Counts.Sum() == before1 + 1 && heard[friend].Count(s => s.Contains("goal is reached")) == 1, "when it is reached every cat finds the same thing, once");
    rooms = new Rooms(house, people); friend.Room.Watched = true; Live(2, a, friend); Check(friend.Room.Goal == week1 / 60 + 2 && friend.Collection.Counts.Sum() == before1 + 1, "also when the server restarts"); friend.Room.Watched = false;
    foreach (string rude in new[] { "goal=-1", "goal=9999", "together=x,25", "together=abcdefgh,500", "rounds=1", "rounds=abcdefgh,9,2,25,5,5,0" })
        try { rooms.Answer("jo", Encoding.ASCII.GetBytes("kittyroom1 2026-12-29\n" + rude), Utc()); Check(false, "the room took " + rude); } catch (FormatException) { }

    // a phone
    foreach (var c in new[] { a, b, friend }) c.Focus.EndRest();
    string Phone(params string[] words) => System.Text.Json.JsonSerializer.Serialize(rooms.Phone("robin", words, (int)TimeZoneInfo.Local.GetUtcOffset(local).TotalMinutes, Utc()));
    int had = a.Study.Sessions.Count; Live(1, a, b);
    Check(Phone("start", "0", "French").Contains("\"running\":true"), "a phone starts the timer"); Live(1, a, b);
    Check(a.Focus.Running && a.Focus.Subject == "French" && a.Focus.Open, "and the cat at home goes to sleep"); Live(30, a, b);
    Phone("stop", "", ""); Live(8, a, b);
    Check(!a.Focus.Running && a.Study.Sessions.Count == had + 1 && a.Study.Sessions.Last() is { Subject: "French", Minutes: 31 or 32 } && b.Study.Sessions.Count == had + 1, "stopping there counts once");
    Phone("start", "25", "Maths"); local = local.AddHours(2); string over = Phone("look"); Live(8, a, b);
    Check(over.Contains("\"running\":false") && a.Study.Sessions.Last() is { Subject: "Maths", Minutes: 25 } && a.Study.Sessions.Count == had + 2, "a countdown runs out with every PC switched off");
    a.StartFocus(0, "secret", Utc(), "Maths"); Live(12, a, b); Check(!Phone("look").Contains("secret") && Phone("look").Contains("Maths"), "it shows what a PC started"); Phone("stop"); Live(8, a, b);
    Check(!a.Focus.Running && a.Study.Sessions.Last() is { Minutes: 12, Goal: "secret" } && a.Study.Sessions.Count == had + 3, "and stops it");
    string See() { Live(1, friend); var f = friend.Room.Friends.Single(x => x.Login == "robin"); return f.Studying + " " + f.Today; }
    foreach (var c in new[] { a, b }) c.Focus.EndRest();
    int sofar = int.Parse(See().Split(' ')[1]);
    Phone("start", "25", "Maths"); Live(15, friend); Check(See() == "True " + sofar, "friends still see you when the phone is in your pocket and every PC is off");
    rooms = new Rooms(house, people); Check(See() == "True " + sofar, "also when the server restarts");
    Live(12, friend); Check(See() == "False " + (sofar + 25), "and what it came to, before you look at the phone again");
    Live(8, a, b, friend); foreach (var c in new[] { a, b, friend }) c.Focus.EndRest();
    a.StudyTogether(50, "Maths"); Live(1, a, friend); rooms = new Rooms(house, people); Live(.5, a, friend);
    Check(friend.Room.Parties.SingleOrDefault()?.From == "robin" && friend.JoinParty(friend.Room.Parties[0].Id, "", Utc()) == null, "a session together survives a restart of the server"); Live(3, a, friend);
    a.Shown = false; Live(6, a, friend);
    Check(friend.Room.Parties.Single() is { From: "jo" } p1 && !p1.Who.Contains("robin"), "whoever began it can still go unseen");
    friend.StopFocus(Utc()); Live(1, a, friend); Check(friend.Room.Parties.Count == 0 && a.Focus.Running, "and is not given away when the others leave");
    a.Shown = true; a.StopFocus(Utc()); Live(8, a, b, friend);
    foreach (var rude in new[] { new[] { "start" }, new[] { "start", "999", "x" }, new[] { "start", "-1", "x" } }) try { rooms.Phone("robin", rude, 0, Utc()); Check(false, "the phone took nonsense"); } catch (FormatException) { }

    // whatever happens, two PCs end up the same and no minute counts twice
    string kim = people.Add("kim");
    a = Pc("one", kim); b = Pc("two", kim);
    var start = local;
    for (int i = 0; i < 120; i++)
    {
        var who = dice.Next(2) == 0 ? a : b;
        switch (dice.Next(7))
        {
            case 0: case 1: who.StartFocus(dice.Next(3) * 10, "", Utc(), "s" + i); break;
            case 2: if (dice.Next(2) == 0) who.StopFocus(Utc()); else who.StartRounds(Rounds.Make(3, 5, 2, 3), "", Utc(), "s" + i); break;
            case 3: unplugged.Add(dice.Next(2) == 0 ? "one" : "two"); break;
            case 4: unplugged.Clear(); break;
            case 5: if (dice.Next(4) == 0) rooms = new Rooms(house, people); if (who == a) a = Pc("one", kim); else b = Pc("two", kim); break;
            default: local = local.AddMinutes(dice.Next(30)); break;
        }
        var awake = dice.Next(4) switch { 0 => new[] { a }, 1 => new[] { b }, _ => new[] { a, b } };
        Live(dice.Next(1, 5), awake);
    }
    unplugged.Clear(); Live(5, a, b); a.StopFocus(Utc()); Live(12, a, b);
    string All(Companion c) => string.Join("\n", c.Journal.Kind("s").OrderBy(p => p.Key).Select(p => p.Key + "=" + p.Value));
    Check(All(a) == All(b) && a.Study.Sessions.Count > 15 && !a.Focus.Running && !b.Focus.Running && a.Focus.Shared.Text(false) == b.Focus.Shared.Text(false), "after a wild day both PCs agree on " + a.Study.Sessions.Count + " sessions");
    Check(a.Study.Sessions.Zip(a.Study.Sessions.Skip(1)).All(p => p.First.Subject != p.Second.Subject || p.First.Utc.AddMinutes(p.First.Minutes) <= p.Second.Utc) && a.Study.Sessions.Sum(s => s.Minutes) <= (local - start).TotalMinutes * 1.5, "each of them once");
    Directory.Delete(house, true);
}

kept.Clear();
var pal = Fresh(300);
pal.MouseX = 1200; pal.MouseY = 600; pal.Fondness = 4;
Run(pal, .1, flat);
Check(pal.Greet(), "says good morning");
Run(pal, 12, flat);
Check(Math.Abs(pal.X + Half - 1200) < 80, "right next to the mouse");
int Visits(int fondness)
{
    int n = 0; var cat = Fresh(); cat.Fondness = fondness; cat.MouseY = 200;
    var place = new Random(5); bool near = false;
    for (int i = 0; i < 30 * 3600; i++)
    {
        if (i % 3000 == 0) cat.MouseX = place.Next(200, 1700);
        cat.Update(1 / 30.0, flat, 2);
        bool now = cat.Pose == Pose.Sit && Math.Abs(Math.Abs(cat.X + Half - cat.MouseX) - 72) < 1;
        if (now && !near) n++;
        near = now;
    }
    return n;
}
int stranger = Visits(0), friendly = Visits(4);
Check(stranger < 2 && friendly > 5, $"a friend comes over to you ({friendly} times an hour, a stranger {stranger})");

var boxed = Fresh();
boxed.BedX = 900; boxed.BedY = 1032; boxed.BedIsBox = true;
did.Clear();
for (int i = 0; i < 30 * 1800; i++) { boxed.Update(1 / 30.0, flat, 2); did.Add(boxed.Pose); if (boxed.InBed && boxed.X + Half != 900) Check(false, "sits beside her box"); }
Check(did.Contains(Pose.Boxed) && !did.Contains(Pose.Nest), "sits in her cardboard box by herself");
boxed.Nap(true, 2); Run(boxed, 30, flat);
Check(boxed.Pose == Pose.BoxNap, "and sleeps in it");
boxed.BedIsBox = false; Run(boxed, .1, flat);
Check(boxed.Pose == Pose.Stretch, "wakes when it is swapped for the basket");

foreach (var (start, at) in new[] { (500.0, 900.0), (300.0, 10.0), (1600.0, 1850.0) })
    for (int n = 0; n < 20; n++)
    {
        var mouser = Fresh(start); var mouse = new Yarn(at, 900, 0, Toss.Mouse);
        mouser.Toy = mouse; mouser.Update(1 / 30.0, flat, 2);
        double far = 0; int i = 0;
        for (; i < 30 * 60 && !mouse.Done; i++) { mouse.Update(1 / 30.0, flat, 2); mouser.Update(1 / 30.0, flat, 2); far = Math.Max(far, Math.Abs(mouse.X - at)); if (mouse.X < 0 || mouse.X > 1816 + 2 * Half) Check(false, "the mouse left the taskbar"); }
        if (far < 100 || i < 90 || i >= 30 * 59 || mouser.Pose != Pose.Happy) Check(false, $"the mouse from {at} ran {far:0} and lasted {i / 30} s, ending in {mouser.Pose}");
    }
Check(true, "chases the wind-up mouse, which gets away twice and is always caught");

var pace = new TypingPace();
bool Type(double each, double seconds) { double due = 0; for (double t = 0; t < seconds; t += 1 / 30.0) { due += each / 30; int n = (int)due; due -= n; pace.Measure(n, 1 / 30.0); } return pace.Fast; }
Check(!Type(1.5, 20) && Type(7, 5) && Type(2.5, 5) && !Type(0, 5), "only fast typing counts, and a short breath in between is fine");
var typist = Fresh(); typist.Typing = true; did.Clear();
for (int i = 0; i < 30 * 120; i++) { typist.Update(1 / 30.0, flat, 2); did.Add(typist.Pose); }
typist.Typing = false; Run(typist, 3, flat);
Check(did.Contains(Pose.Type) && typist.Pose != Pose.Type, "paws along, and stops when you do");

byte[] Sky(int code, double warm) => Encoding.UTF8.GetBytes($"{{\"current_units\":{{\"temperature_2m\":\"C\"}},\"current\":{{\"time\":\"2026-12-28T12:00\",\"temperature_2m\":{warm.ToString(System.Globalization.CultureInfo.InvariantCulture)},\"weather_code\":{code}}}}}");
Check(Weather.Read(Sky(61, 2.5)) == Dress.Umbrella && Weather.Read(Sky(73, -1)) == Dress.Scarf && Weather.Read(Sky(3, 4.9)) == Dress.Scarf && Weather.Read(Sky(0, 18)) == Dress.None && Weather.Read(Sky(95, 25)) == Dress.Umbrella, "an umbrella for rain, a scarf for snow and cold");
Check(Weather.Read(Sky(51, 9)) == Dress.None && Weather.Read(Sky(51, 3)) == Dress.Scarf && Weather.Read(Sky(53, 9)) == Dress.Umbrella, "no umbrella for a drizzle too light to feel");
kept.Clear();
var asked = new List<string>(); string answer = ""; bool offline = false;
var sky = new Weather(Get, Set, url => { lock (asked) asked.Add(url); if (offline) throw new IOException("offline"); return url.Contains("geocoding") ? Encoding.UTF8.GetBytes(answer) : Sky(61, 9); });
string? Wait(Weather w, double each = .1) { for (int i = 0; i < 100; i++) { var said = w.Tick(each); if (said != null) return said; System.Threading.Thread.Sleep(3); } return null; }
Check(Wait(sky) == null && asked.Count == 0, "asks nothing about the weather until she is told a place");
answer = "{\"generationtime_ms\":0.5}"; sky.Set("Nowhere & such");
Check(Wait(sky)!.Contains("couldn't find") && sky.Place == "" && asked[0].EndsWith("name=Nowhere%20%26%20such"), "says so when a place isn't on the map");
answer = "{\"results\":[{\"name\":\"Ghent\",\"latitude\":51.05432,\"longitude\":3.71667,\"country\":\"Belgium\"}]}"; sky.Set("ghent");
Check(Wait(sky) == "I'll dress for the weather in Ghent, Belgium." && Wait(sky) == null && sky.Wear == Dress.Umbrella && asked[^1].Contains("latitude=51.05&longitude=3.72"), "finds a place and looks up the weather there, roughly");
Check(new Weather(Get, Set, _ => throw new IOException()).Place == "Ghent, Belgium", "remembers the place");
offline = true;
for (int i = 0; i < 40; i++) { sky.Tick(300); System.Threading.Thread.Sleep(3); }
Check(sky.Wear == Dress.None, "puts the umbrella away after hours without news");
sky.Set(""); offline = false; Wait(sky); lock (asked) asked.Clear();          // one may still have been on its way
Wait(sky, 3600);
Check(asked.Count == 0 && kept["Weather"] == "", "asks nothing any more when switched off");

kept.Clear();
var mind = new Companion(Get, Set, _ => throw new IOException(), null, null);
var her = Fresh(); her.Did = mind.Did;
mind.Reminders.Add("tea", DateTime.UtcNow.AddMinutes(-1));
Check(mind.Tick(.03, DateTime.Now, 0, 0, false, her, null) == "tea" && her.Pose == Pose.Meow && mind.Hats.Count(h => h != null) == 7, "meows with a reminder");
Run(her, 10, flat); her.Pet();
Check(mind.Diary.Lines(DateTime.Now, DateTime.Now)[0].StartsWith("Today: 1 pet"), "writes a pet in the diary");
kept["Friendship"] = "70"; mind = new Companion(Get, Set, _ => throw new IOException(), null, null);
Run(her, 5, flat); while (her.Pose != Pose.Sit) Run(her, .1, flat);
var morning = DateTime.Today.AddHours(9);
mind.Tick(.03, morning, 0, 0, false, her, null);
bool hello = her.Pose == Pose.Meow; Run(her, 5, flat); while (her.Pose != Pose.Sit) Run(her, .1, flat);
mind.Tick(.03, morning.AddHours(1), 0, 0, false, her, null);
Check(hello && her.Pose == Pose.Sit && mind.Hats.Count(h => h != null) == 8, "greets a friend once each morning");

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
Check(CatArt.FindCats(cats)!.Length == 0 && CatArt.Cats.Length == 5, "the template itself is not a cat");
File.WriteAllBytes(Path.Combine(cats, "Luna.png"), good);
File.WriteAllBytes(Path.Combine(cats, "Loewie.png"), good);
File.WriteAllBytes(Path.Combine(cats, "Half.png"), good[..(good.Length / 2)]);
File.WriteAllText(Path.Combine(cats, "Text.png"), "not a picture at all, only some words that go on for a bit");
File.WriteAllBytes(Path.Combine(cats, "Empty.png"), Array.Empty<byte>());
File.WriteAllBytes(Path.Combine(cats, "Small.png"), Png(new uint[100], 10, 10));
var refused = CatArt.FindCats(cats)!;
Check(CatArt.Cats.SequenceEqual(new[] { "Loewie", "Ginger", "Grey", "Black", "Cream", "Luna" }) && refused.Length == 5, "takes a good cat from the folder and says what is wrong with the others");
Check(CatArt.FindCats(cats) == null, "doesn't read the folder again when nothing changed");
File.Delete(Path.Combine(cats, "Luna.png"));
Check(art.Render(Pose.Sit, 1, false, Hat.None, S, 5).SequenceEqual(art.Render(Pose.Sit, 1, false, Hat.None, S)), "a cat whose file disappears turns back into the tabby");
foreach (string f in Directory.GetFiles(cats, "*.png")) File.Delete(f);
// the same picture in blocks of 2 by 2, so that each size holds exactly as much
byte[] Sheet(double size) { int w = (int)(760 * size), h = (int)(1106 * size); return Png(Enumerable.Range(0, w * h).Select(i => { int x = (int)(i % w / size / 2), y = (int)(i / w / size / 2); return (uint)(x * 5 % 4 * 85) << 24 | (uint)(x * 37 % 256) << 16 | (uint)(y * 53 % 256) << 8 | (uint)((x + y) * 11 % 256); }).ToArray(), w, h); }
File.WriteAllBytes(Path.Combine(cats, "A.png"), Sheet(1));
File.WriteAllBytes(Path.Combine(cats, "Double.png"), Sheet(2));
File.WriteAllBytes(Path.Combine(cats, "Halved.png"), Sheet(.5));
File.WriteAllBytes(Path.Combine(cats, "Odd.png"), Png(Enumerable.Repeat(0xff804020, 1664 * 2420).ToArray(), 1664, 2420));
File.WriteAllBytes(Path.Combine(cats, "Wide.png"), Png(new uint[1106 * 1106], 1106, 1106));
File.WriteAllBytes(Path.Combine(cats, "Huge.png"), Png(new uint[3800 * 5530], 3800, 5530));
refused = CatArt.FindCats(cats)!;
Check(CatArt.Cats.Skip(5).SequenceEqual(new[] { "A", "Double", "Halved", "Odd" }) && refused.Length == 2 && refused[0].Contains("too large") && refused[1].Contains("shape"), "takes a picture of another size, but not of another shape or a giant one");
uint[] exact = art.Render(Pose.Sit, 1, false, Hat.None, S, 5);
bool Alike(int cat) => art.Render(Pose.Sit, 1, false, Hat.None, S, cat).Zip(exact).All(p => new[] { 0, 8, 16, 24 }.All(b => Math.Abs((int)(p.First >> b & 255) - (int)(p.Second >> b & 255)) <= 1));
Check(exact.Distinct().Count() > 100 && Alike(6) && Alike(7), "and makes it fit, without changing how the cat looks");
Check(art.Render(Pose.Sit, 1, false, Hat.None, S, 8).Any(p => p == 0xff804020), "also when it isn't a whole number of times larger");
Directory.Delete(cats, true);
CatArt.FindCats(cats);

var voices = new Random(1);
foreach (var (name, wav, least, most) in Enumerable.Range(1, 40).Select(n => ("meow" + n, Sounds.Meow(voices), .6, 1.8)).Append(("purr", Sounds.Purr(voices), 3.0, 3.0)))
{
    File.WriteAllBytes(Path.Combine(outDir, name + ".wav"), wav);
    var heard = Enumerable.Range(0, (wav.Length - 44) / 2).Select(i => Math.Abs((int)BitConverter.ToInt16(wav, 44 + i * 2))).ToList();
    double seconds = heard.Count / (double)BitConverter.ToInt32(wav, 24);
    Check(seconds > least - .01 && seconds < most + .01 && heard.Max() is > 7500 and < 13000 && heard[^1] < 200, $"a {name} is {seconds:0.00} seconds long, not too loud, and ends softly");
}

for (int cat = 0; cat < CatArt.Cats.Length; cat++)
    foreach (var pose in new[] { Pose.Sit, Pose.Walk, Pose.Sleep, Pose.Groom, Pose.Happy, Pose.Crouch, Pose.Stalk, Pose.Stretch, Pose.Meow, Pose.Eat, Pose.Nest, Pose.Yawn, Pose.Pant, Pose.Type, Pose.Boxed, Pose.BoxNap })
        for (double t = 0; t < 2.5; t += 0.1)
            if (!art.Render(pose, t, false, Hat.None, S, cat).Skip((H - 1) * W).Any(p => p >> 24 > 100))
                Check(false, $"{CatArt.Cats[cat]} {pose} floats at t={t:0.00}");
Check(true, "every cat keeps its paws on the taskbar");

// the moves, one row per cat, for looking at
var tricks = new[] { (Pose.Sit, 1.0), (Pose.Crouch, 0.1), (Pose.Leap, 0.1), (Pose.Dive, 0.1), (Pose.Climb, 0.1), (Pose.Stalk, 0.3), (Pose.Stretch, 1.25), (Pose.Meow, 0.5), (Pose.Eat, 0.1), (Pose.Eat, 2.1), (Pose.Parachute, 1.0), (Pose.Nest, 1.0), (Pose.Nest, 10.0), (Pose.Yawn, 1.2), (Pose.Pant, .1), (Pose.Type, .1), (Pose.Type, .35), (Pose.Boxed, 1.0), (Pose.BoxNap, 10.0), (Pose.Run, .1), (Pose.Run, .6) };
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

// dressed for the weather
var outside = new[] { (Pose.Sit, 1.0), (Pose.Walk, .15), (Pose.Groom, .2), (Pose.Happy, .6), (Pose.Meow, .5), (Pose.Sleep, 1.0), (Pose.Sleep, 10.0), (Pose.Stalk, .3), (Pose.Leap, .1), (Pose.Climb, .1), (Pose.Held, .3), (Pose.Type, .1), (Pose.Parachute, 1.0), (Pose.Boxed, 1.0) };
var wardrobe = new[] { (Dress.Umbrella, Hat.None), (Dress.Umbrella, Hat.Witch), (Dress.Scarf, Hat.None), (Dress.Scarf, Hat.Winter) };
var rail = new uint[outside.Length * W * wardrobe.Length * H];
for (int row = 0; row < wardrobe.Length; row++)
    for (int i = 0; i < outside.Length; i++)
    {
        var img = art.Render(outside[i].Item1, outside[i].Item2, i == 1 && row % 2 == 1, wardrobe[row].Item2, S, 0, wardrobe[row].Item1);
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) rail[(row * H + y) * outside.Length * W + i * W + x] = OnTop(img[y * W + x], 0xFF7FB2E0);
    }
File.WriteAllBytes(Path.Combine(outDir, "weather.png"), Png(rail, outside.Length * W, wardrobe.Length * H));

// her things, larger
var things = new[] { (Thing.Yarn, 0), (Thing.Yarn, 6), (Thing.Treat, 0), (Thing.Treat, 1), (Thing.Treat, 2), (Thing.Laser, 0), (Thing.Bed, 0), (Thing.Mouse, 0), (Thing.Mouse, 1), (Thing.Box, 0) };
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

return 0;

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

/// <summary>Two PCs of one person and one of somebody else, against a server that is really there.</summary>
static class RealServer
{
    static byte[] Post(string url, string key, byte[] letter)
    {
        using var web = new System.Net.Http.HttpClient();
        using var ask = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Post, url) { Content = new System.Net.Http.ByteArrayContent(letter) };
        ask.Headers.Authorization = new("Bearer", key);
        try { using var answer = web.Send(ask); return answer.IsSuccessStatusCode ? answer.Content.ReadAsByteArrayAsync().Result : throw new IOException("status " + (int)answer.StatusCode); }
        catch (System.Net.Http.HttpRequestException e) { throw new IOException(e.Message, e); }
    }

    static (Study Study, Sync Sync) Pc(string link)
    {
        var settings = new Dictionary<string, string>();
        var journal = new Journal(null, "pc" + Guid.NewGuid().ToString("N")[..8]);
        var sync = new Sync(n => settings.TryGetValue(n, out var v) ? v : "", (n, v) => settings[n] = v, journal, Post);
        if (sync.Use(link) is { } wrong) throw new Exception(wrong);
        return (new Study(_ => "", (_, _) => { }, journal), sync);
    }

    static void Go(Sync sync)
    {
        for (int i = 0; i < 400; i++) { sync.Tick(i == 0 ? 1000 : .01, DateTime.Now); System.Threading.Thread.Sleep(25); if (i > 5 && sync.Status != "Not synced yet") break; }
        if (!sync.Status.StartsWith("Synced")) throw new Exception(sync.Status);
    }

    static Room Room(Sync sync, string cat) => new(_ => "", (_, _) => { }, sync, Post) { Card = () => TaskbarKitty.Room.CardOf(cat, false, "Loewie", 0) };

    static void Go(Room room, TimerState? timer)
    {
        for (int i = 0; i < 400; i++) { room.Tick(i == 0 ? 1000 : .01, DateTime.Now, timer, false); System.Threading.Thread.Sleep(10); if (i > 20 && room.Open) break; }
        if (!room.Open || room.Trouble != null) throw new Exception(room.Trouble);
    }

    public static int Test(string[] args)
    {
        bool Check(bool ok, string what) { Console.WriteLine((ok ? "ok: " : "FAIL: ") + what); return ok; }
        const string goal = "Hoofdstuk 3, a/b & 100%", subject = "Fran\u00e7ais/\u732b";
        bool Has(Study study) => study.Sessions.Count == 1 && study.Sessions[0].Goal == goal && study.Sessions[0].Subject == subject && study.Subjects.Contains(subject) && study.Fish == 2;
        var home = Pc(args[1]);
        if (args[0] == "--synced") { Go(home.Sync); return Check(Has(home.Study), "the server still knows everything after a restart") ? 0 : 1; }
        home.Study.Log(50, goal, DateTime.UtcNow.AddHours(-1), Study.DayOf(DateTime.Now), subject);
        Go(home.Sync);
        var work = Pc(args[1]); Go(work.Sync);
        var other = Pc(args[2]); Go(other.Sync);
        // and the room
        var here = Room(home.Sync, "Pip"); var there = Room(other.Sync, "Inky");
        var timer = new TimerState { Turn = 1, Id = Journal.NewId(), Started = DateTime.UtcNow.AddMinutes(-3), Seen = DateTime.UtcNow, Goal = "secret", Subject = subject };
        Go(there, null); Go(here, timer); Go(there, null);
        var friend = there.Friends.Single();
        if (!Check(friend.Cat == "Pip" && friend.Studying && friend.Subject == subject && friend.Today == 50, "a friend sees who is studying")) return 1;
        there.Give(friend.Login, false); Go(there, null); Go(here, timer);
        var mine = Room(work.Sync, "Pip"); Go(mine, null);
        if (!Check(here.Gifts.Count == 1 && mine.Timer?.Id == timer.Id && mine.Timer.Goal == "secret", "a treat arrives, and the timer is on your other PC")) return 1;
        return Check(Has(work.Study), "another PC gets the session, its subject and its fish") & Check(other.Study.Sessions.Count == 0, "and somebody else doesn't") ? 0 : 1;
    }
}

sealed class Home : IHome
{
    public readonly HashSet<string> On = new();
    public string System => "Windows";
    public int Cat { get; set; }
    public int SecondLook { get; set; }
    public int Hat { get; set; }
    public int Size { get; set; } = CatArt.Normal;
    public string Name { get; set; } = "";
    public string SecondName { get; set; } = "";
    public DateTime Born => new(2026, 1, 1);
    public bool this[string name] { get => On.Contains(name); set { if (value) On.Add(name); else On.Remove(name); } }
    public void LookForCats() { }
    public void OpenCatsFolder() { }
    public int Checked;
    public void CheckForUpdate() => Checked++;
    public void Feed() { }
    public void Show(int find) { }
    public int SecondHat { get; set; }
    public string Played = "", Saved = "";
    public void Play(string game) => Played += game + " ";
    public bool DecimalComma => true;
    public void Save(string name, string text) => Saved = name + "\n" + text;
    public byte[]? Copied; public bool Locked;
    public void SavePicture(string name, byte[] png) => Saved = name + "\n" + png.Length;
    public bool CopyPicture(byte[] png) { if (!Locked) Copied = png; return !Locked; }
    public Shortcut? Keys { get; private set; }
    public string? UseKeys(Shortcut? keys) { if (keys?.Key == 'X') return "taken"; Keys = keys; return null; }
}

/// <summary>Only writes down what would ring.</summary>
sealed class Bells : Alerts
{
    public readonly List<string> Rung = new(); public readonly HashSet<string> Gone = new();
    public Bells(string folder) : base(folder, null) { }
    public override System.Threading.Tasks.Task<bool> Ring(string address) { Rung.Add(address); return System.Threading.Tasks.Task.FromResult(!Gone.Contains(address)); }
}
