# Taskbar Kitty

A little tabby cat that lives on your Windows 11 taskbar, climbs on your windows and studies with you.

![Every pose with every hat](docs/poses.png)

## Install

1. Put `TaskbarKitty.exe` somewhere it can stay, such as Documents.
2. Double-click it. If Windows says it "protected your PC", choose **More info**, then **Run anyway**. It says that because the app isn't signed.
3. Right-click the cat, choose **Open Taskbar Kitty**, and switch on **Settings** > **Start with Windows** to have the cat back after every restart.

There is nothing else to install: the window uses Microsoft Edge WebView2, which is part of Windows 11. He doesn't need admin rights.

## On a Mac

It needs macOS 12 or later, on an Apple or Intel processor.

1. Unzip `TaskbarKitty-mac.zip` and move **Taskbar Kitty** to Applications.
2. Open it. macOS stops it the first time because the app isn't signed: go to **System Settings** > **Privacy & Security** and choose **Open Anyway**.

He sits on top of the Dock, and his menu is under the cat in the menu bar. Everything works as below, and from version 1.3.0 on he updates by himself too, as long as he is in Applications. Download the new version by hand once if you have 1.2.0.

## Updates

He looks for a new release on GitHub shortly after he starts and every few hours after that, checks the download against GitHub's checksum, and restarts as the new version. He then says so once near the clock; click the message to read what changed. Switch off **Settings** > **Update automatically** to stop that. Without the internet everything else still works. Versions 1.0.0 and older can't do this: download the new exe once by hand.

## Things to do

- **Click** him to pet him.
- **Drag** him to pick him up, then let go to drop or throw him. From high up he floats back down in his basket, under a little parachute.
- **Right-click** him, or his icon near the clock, for the menu: start or stop studying, give a treat, play, set a reminder, or hide him for a while.
- **Open Taskbar Kitty**, in that menu, for everything else.

| In the window | What is there |
| --- | --- |
| **Timer** | Your subjects, each with today's time. See [Studying](#studying). |
| **Stats** | What you studied by day, week or month, and a plan for the week. |
| **Finds and diary** | The twelve things he can find for you, the golden fish you have earned, and how his days were. |
| **Looks** | The cat's name, male or female, which cat it is, hat, and a slider for the size. |
| **Settings** | A basket or a cardboard box, a second cat, sounds, quiet times, clothes for the weather, updates and sync. |

The sounds are of [real cats](src/TaskbarKitty/Cat/sounds/README.txt), with thanks to Joseph Sardin of BigSoundBank and Kerzoven. They are off until you switch them on.

## Studying

Add your subjects under **Timer**, and press play next to one. The **Stopwatch** counts up until you stop, for at most 3 hours. The **Countdown** runs for as long as you choose. Say what you want to finish if you like. The cat sleeps meanwhile. Press play next to another subject to go straight on with that one.

When you stop, or the time is up:

- the cat asks if you finished what you wanted to: yes, partly or not yet.
- from 15 minutes on you earn a golden fish, with one for every 25 minutes, and get something the cat found: a button, a feather, or with luck something rare.
- there is a break of 5 minutes, or 10 after 50 minutes of work, in which the cat wants to play.

Everything from 1 minute on counts for your totals. Time in which the PC was off or asleep doesn't. A new day starts at 5:00, so a late evening belongs to the day it began on.

**Stats** > **Plan for the week** is for a number of days, not a streak. A day with 15 minutes counts, and the week that goes as planned brings you a find you don't have yet, the rarest first. You never hear about a day you missed.

## Sync between PCs

What you achieve can be the same on all your PCs: study sessions with their subjects and goals, finds, fish and friendship. His looks, name and settings, the reminders and the week's plan stay on each PC. This goes through a small server of your own, at home for instance, and nowhere else. Without one everything stays on the PC.

You need Docker on the server:

```bash
git clone https://github.com/mokingcs/taskbarkitty
cd taskbarkitty/src/TaskbarKitty.Server
echo "KITTY_URL=http://192.168.1.10:8080" > .env      # how your PCs reach this server
docker compose up -d --build
docker compose exec kitty dotnet TaskbarKitty.Server.dll add sam
```

The last line makes a link for one person. On each PC, paste it in **Settings** > **Sync between your PCs**. The same place then shows when he last synced. He works without the server too, and catches up when it is back.

- The link works like a password: whoever has it can read and add to your progress. `add sam` again makes a new link and stops the old one, `remove sam` only stops it, and `list` shows who there is.
- Everyone gets a link and a file of their own, and can't see anybody else's.
- Plain `http://` is only accepted for a server at home or on Tailscale. To reach it from anywhere else, use Tailscale, or put a reverse proxy with `https://` in front of it. Don't open port 8080 to the internet.
- Everything is in the volume `kittysync_kitty`: `people.txt` and a text file for each person. Stop the server before you put back a backup. If the volume is lost, the PCs fill a new server again once they have a new link.
- To update: `git pull`, then `docker compose up -d --build`.

## What he notices

He notices what the PC is doing: he yawns when the battery is low or it is past midnight, and pants when the processor has been busy for a while. None of that leaves the PC.

He only counts key presses to know that you are typing, never which keys, and stores nothing about them. On Windows turning the mouse wheel can look like typing to him.

Pet him, feed him, play and study with him, and you become friends, up to best friends after about three weeks. A friend says good morning, comes over to the mouse more often, and has a bow and later a crown to wear. He never likes you less for being away.

The weather comes from [open-meteo.com](https://open-meteo.com). It gets the name of the town you typed once, and after that its place on the map, to about a kilometre, every half hour. Nothing is asked until you type a town.

Left alone he sits, wanders, washes, meows, stretches and sleeps. Rest the mouse near him and he stalks it and pounces. Walk away from the PC and he sleeps until you're back. He hides while a game or video is full screen.

He has a Santa hat for winter, a straw hat for summer and a pumpkin for autumn. **By season** picks one for him, and he goes bareheaded in spring. He also dresses up as a witch for the last week of October, and wears a party hat at New Year and every year on the day he moved in.

He hops onto the tops of open windows, climbs their sides, rides along when you move them, and walks across to your other screens. He cannot get above a maximised window, as there is no room.

## Remove

Switch off **Settings** > **Start with Windows**, choose **Quit**, then delete the exe.

## Build

Needs a recent .NET SDK. Works on Windows, macOS and Linux:

```bash
dotnet build src/TaskbarKitty -c Release -o dist
```

Check his behaviour and redraw the pictures:

```bash
dotnet run --project tools/Preview -- preview src/TaskbarKitty/kitty.ico
```

Click through the window in Chrome, and sync two PCs through a real server:

```bash
bash tools/test-page.sh preview
bash tools/test-server.sh
```

GitHub runs all of that for every push, and also opens the window from the finished exe on Windows. Pull requests are tried on a Mac too.

The Mac version has to be built on a Mac. This makes the app and a zip of it in `dist/mac`:

```bash
bash src/TaskbarKitty.Mac/build.sh
```

## Add a cat

1. In the window, choose **Looks** > **Add your own**. That opens a folder with a template and these steps.
2. Copy `Template/Loewie.png` into the folder as `Name.png`. The file name is the name in the menu.
3. Replace each drawing with the new cat's, keeping the picture's size and each drawing's place, size and facing. The hats and eyelids are in the same picture. Save as an 8-bit RGBA PNG.
4. Choose the new cat under **Looks**. If something is wrong with the picture, a message says what.

To put a cat in the app for everyone, add the picture to `src/TaskbarKitty/Cat/cats` instead, run the check above, look at `preview/tricks.png` and build.

## Release

Raise `<Version>` in both `TaskbarKitty.csproj` and `TaskbarKitty.Mac.csproj`, build, and publish a GitHub release tagged `v` plus that version with `TaskbarKitty.exe` and `TaskbarKitty-mac.zip` attached. The two must match: a cat won't take an exe that isn't newer than itself. Every installed copy picks it up, so only release what you've tried.

## Thanks

The window's lettering is [Nunito](src/TaskbarKitty/Cat/app/nunito-OFL.txt), under the SIL Open Font License. On Windows the window is shown by [Microsoft Edge WebView2](src/TaskbarKitty/WebView2-LICENSE.txt).
