# Taskbar Kitty

A little tabby cat that lives on your Windows 11 taskbar and climbs on your windows.

![Every pose with every hat](docs/poses.png)

## Install

1. Put `TaskbarKitty.exe` somewhere it can stay, such as Documents.
2. Double-click it. If Windows says it "protected your PC", choose **More info**, then **Run anyway**. It says that because the app isn't signed.
3. Right-click the cat and tick **Start with Windows** to have her back after every restart.

There is nothing else to install. She doesn't need admin rights.

## Updates

She looks for a new release on GitHub shortly after she starts and every few hours after that, checks the download against GitHub's checksum, and restarts as the new version. She then says so once near the clock; click the message to read what changed. Untick **Update automatically** to stop that. Without the internet everything else still works. Versions 1.0.0 and older can't do this: download the new exe once by hand.

## Things to do

- **Click** her to pet her.
- **Drag** her to pick her up, then let go to drop or throw her. From high up she opens a little parachute and floats back down.
- **Right-click** her, or her icon near the clock, for short or long naps, meows, yarn, walks, hats, size and quit.
- **Throw yarn** tosses a ball from the mouse pointer for her to chase.
- **Name her** and she goes by it in the menu, near the clock and in her messages.
- **Second cat** brings her a friend, with a name of her own.
- **Stay on the taskbar** keeps her off your windows while you work.
- **Pounce on the mouse** can be unticked if she gets in your way.
- **Sounds** lets you hear her meow and purr. It is off until you tick it.
- **Hide** sends her away for an hour or until tomorrow. Click her icon near the clock to have her back sooner.
- **Break reminder** makes her mew after 50 minutes without a pause.

Left alone she sits, wanders, washes, meows, stretches and sleeps. Rest the mouse near her and she stalks it and pounces. Walk away from the PC and she sleeps until you're back. She hides while a game or video is full screen.

She has a Santa hat for winter, a straw hat for summer and a pumpkin for autumn. **By season** picks one for her, and she goes bareheaded in spring.

She hops onto the tops of open windows, climbs their sides, rides along when you move them, and walks across to your other screens. She cannot get above a maximised window, as there is no room.

## Remove

Untick **Start with Windows**, choose **Quit**, then delete the exe.

## Build

Needs a recent .NET SDK. Works on Windows, macOS and Linux:

```bash
dotnet build src/TaskbarKitty -c Release -o dist
```

Check her behaviour and redraw the pictures:

```bash
dotnet run --project tools/Preview -- preview src/TaskbarKitty/kitty.ico
```

## Add a cat

1. Copy `src/TaskbarKitty/Cat/tabby.png` to `src/TaskbarKitty/Cat/cats/Name.png`. The file name is the name in the menu.
2. Replace each drawing with the new cat's, keeping the image size and each drawing's place, size and facing. The hats and eyelids are in the same sheet. Save as an 8-bit RGBA PNG.
3. Run the check above, which makes sure every cat's paws reach the taskbar, and look at `preview/tricks.png`.
4. Build. A **Cat** menu appears as soon as there is more than one.

## Release

Raise `<Version>` in `TaskbarKitty.csproj`, build, and publish a GitHub release tagged `v` plus that version with `TaskbarKitty.exe` attached. The two must match: a cat won't take an exe that isn't newer than itself. Every installed copy picks it up, so only release what you've tried.
