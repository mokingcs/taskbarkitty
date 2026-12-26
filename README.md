# Taskbar Kitty

A little tabby cat that lives on your Windows 11 taskbar and climbs on your windows.

![Every pose with every hat](docs/poses.png)

## Install

1. Put `TaskbarKitty.exe` somewhere it can stay, such as Documents.
2. Double-click it. If Windows says it "protected your PC", choose **More info**, then **Run anyway**. It says that because the app isn't signed.
3. Right-click the cat and tick **Settings** > **Start with Windows** to have her back after every restart.

There is nothing else to install. She doesn't need admin rights.

## On a Mac

The Mac version is new and has only been tested on GitHub's Macs. It needs macOS 12 or later, on an Apple or Intel processor.

1. Unzip `TaskbarKitty-mac.zip` and move **Taskbar Kitty** to Applications.
2. Open it. macOS stops it the first time because the app isn't signed: go to **System Settings** > **Privacy & Security** and choose **Open Anyway**.

She sits on top of the Dock, and her menu is under the cat in the menu bar. Everything works as below, and from version 1.3.0 on she updates by herself too, as long as she is in Applications. Download the new version by hand once if you have 1.2.0.

## Updates

She looks for a new release on GitHub shortly after she starts and every few hours after that, checks the download against GitHub's checksum, and restarts as the new version. She then says so once near the clock; click the message to read what changed. Untick **Settings** > **Update automatically** to stop that. Without the internet everything else still works. Versions 1.0.0 and older can't do this: download the new exe once by hand.

## Things to do

- **Click** her to pet her.
- **Drag** her to pick her up, then let go to drop or throw her. From high up she floats back down in her basket, under a little parachute.
- **Right-click** her, or her icon near the clock, for the menu.

| In the menu | What it does |
| --- | --- |
| **Give a treat** | Drops a fish biscuit from the mouse pointer, and she comes to eat it. |
| **Play** > **Throw yarn** | Tosses a ball from the mouse pointer for her to chase. |
| **Play** > **Laser pointer** | Puts a red dot at the mouse for half a minute. She runs after it and pounces when it holds still. Click to switch it off. |
| **Play**, **Nap** | Walks, meows, short naps and long ones. |
| **Looks** | Which cat she is, her hat, her size and her name. |
| **Settings** > **Second cat** | Brings her a friend, with a name of her own. They wash and sleep side by side, and chase each other along the taskbar. |
| **Settings** > **Bed** | Puts a basket on the taskbar for her long naps. Drag it where you like. |
| **Settings** > **Stay on the taskbar** | Keeps her off your windows while you work. |
| **Settings** > **Pounce on the mouse** | Untick it if she gets in your way. |
| **Settings** > **Sounds** | Lets you hear her meow and purr. Off until you tick it. |
| **Settings** > **Break reminder** | Makes her meow after 50 minutes without a pause. |
| **Hide** | Sends her away for an hour or until tomorrow. Click her icon near the clock to have her back sooner. |

She notices what the PC is doing: she yawns when the battery is low or it is past midnight, and pants when the processor has been busy for a while. None of that leaves the PC.

Left alone she sits, wanders, washes, meows, stretches and sleeps. Rest the mouse near her and she stalks it and pounces. Walk away from the PC and she sleeps until you're back. She hides while a game or video is full screen.

She has a Santa hat for winter, a straw hat for summer and a pumpkin for autumn. **By season** picks one for her, and she goes bareheaded in spring. She also dresses up as a witch for the last week of October, and wears a party hat at New Year and every year on the day she moved in.

She hops onto the tops of open windows, climbs their sides, rides along when you move them, and walks across to your other screens. She cannot get above a maximised window, as there is no room.

## Remove

Untick **Settings** > **Start with Windows**, choose **Quit**, then delete the exe.

## Build

Needs a recent .NET SDK. Works on Windows, macOS and Linux:

```bash
dotnet build src/TaskbarKitty -c Release -o dist
```

Check her behaviour and redraw the pictures:

```bash
dotnet run --project tools/Preview -- preview src/TaskbarKitty/kitty.ico
```

The Mac version has to be built on a Mac. This makes the app and a zip of it in `dist/mac`:

```bash
bash src/TaskbarKitty.Mac/build.sh
```

## Add a cat

1. Right-click her, then **Looks** > **Cat** > **Open cats folder**. It holds a template and these steps.
2. Copy `Template/Loewie.png` into the folder as `Name.png`. The file name is the name in the menu.
3. Replace each drawing with the new cat's, keeping the picture's size and each drawing's place, size and facing. The hats and eyelids are in the same picture. Save as an 8-bit RGBA PNG.
4. Choose her under **Cat**. If something is wrong with the picture, a message says what.

To put a cat in the app for everyone, add the picture to `src/TaskbarKitty/Cat/cats` instead, run the check above, look at `preview/tricks.png` and build.

## Release

Raise `<Version>` in both `TaskbarKitty.csproj` and `TaskbarKitty.Mac.csproj`, build, and publish a GitHub release tagged `v` plus that version with `TaskbarKitty.exe` and `TaskbarKitty-mac.zip` attached. The two must match: a cat won't take an exe that isn't newer than itself. Every installed copy picks it up, so only release what you've tried.
