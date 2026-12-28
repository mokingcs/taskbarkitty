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
| **Play** > **Wind-up mouse** | Lets a toy mouse loose. It runs from her and slips away twice before she has it. |
| **Focus** | Say what you want to finish and for how long, or work until you stop. She sleeps meanwhile. See [Studying](#studying). |
| **Give a golden fish** | Her favourite. It is only there when you have earned one by studying. |
| **Her finds** | The twelve things she can find for you. Click one to have another look at it. |
| **Remind me** | Type a few words, and she meows with them after 5 minutes to 2 hours. The ones still to come are in the same menu; click one to cancel it. |
| **Diary** | How many pets, treats and games she had today and yesterday, how long she slept, how close you are, and what you studied. |
| **Play**, **Nap** | Walks, meows, short naps and long ones. |
| **Looks** | Which cat she is, her hat, her size and her name. |
| **Looks** > **Dress for the weather** | Type your town, and she has an umbrella when it rains and a scarf when it is cold or snows. Off until you do. |
| **Settings** > **Second cat** | Brings her a friend, with a name of her own. They wash and sleep side by side, and chase each other along the taskbar. |
| **Settings** > **Bed** | Puts a basket on the taskbar for her long naps. Drag it where you like. |
| **Settings** > **Cardboard box** | The same, but a box. She also sits in it when she is awake. |
| **Settings** > **Stay on the taskbar** | Keeps her off your windows while you work. |
| **Settings** > **Pounce on the mouse** | Untick it if she gets in your way. |
| **Settings** > **Paw along when I type** | She taps on a little keyboard of her own when you type fast. |
| **Settings** > **Quiet times** | The hours in which she makes no sound, or hides. **Come back** calls her until the next ones. |
| **Settings** > **Sounds** | Lets you hear her meow and purr. Off until you tick it. They are [real cats](src/TaskbarKitty/Cat/sounds/README.txt), with thanks to Joseph Sardin of BigSoundBank and Kerzoven. |
| **Settings** > **Break reminder** | Makes her meow after 50 minutes without a pause. |
| **Hide** | Sends her away for an hour or until tomorrow. Click her icon near the clock to have her back sooner. |

## Studying

Choose **Focus**, a time, and what you want to finish. When the time is up:

- she tells you, and asks if you finished it. Click her to answer: yes, partly or not yet.
- she has earned a golden fish, and has found you something: a button, a feather, or with luck something rare. Every 25 minutes are worth a fish, and a session of 15 minutes is worth one too.
- there is a break of 5 minutes, or 10 after 50 minutes of work, in which she wants to play. Then she asks if you are ready for another round.

**Until I stop** counts up instead, for at most 3 hours. Time in which the PC was off or asleep doesn't count. Sessions under 5 minutes aren't kept.

**Focus** > **Plan for the week** is for a number of days, not a streak. A day with 15 minutes counts, and the week that goes as planned brings you a find you don't have yet, the rarest first. She never mentions a day you missed.

## Sync between PCs

What you achieve can be the same on all your PCs: study sessions with their goals, finds, fish and friendship. Her looks, name and settings, the reminders and the week's plan stay on each PC. This goes through a small server of your own, at home for instance, and nowhere else. Without one everything stays on the PC.

You need Docker on the server:

```bash
git clone https://github.com/mokingcs/taskbarkitty
cd taskbarkitty/src/TaskbarKitty.Server
echo "KITTY_URL=http://192.168.1.10:8080" > .env      # how your PCs reach this server
docker compose up -d --build
docker compose exec kitty dotnet TaskbarKitty.Server.dll add sam
```

The last line makes a link for one person. On each PC, paste it in **Settings** > **Sync between PCs**. The same place then shows when she last synced. She works without the server too, and catches up when it is back.

- The link works like a password: whoever has it can read and add to your progress. `add sam` again makes a new link and stops the old one, `remove sam` only stops it, and `list` shows who there is.
- Everyone gets a link and a file of their own, and can't see anybody else's.
- Plain `http://` is only accepted for a server at home or on Tailscale. To reach it from anywhere else, use Tailscale, or put a reverse proxy with `https://` in front of it. Don't open port 8080 to the internet.
- Everything is in the volume `kittysync_kitty`: `people.txt` and a text file for each person. Stop the server before you put back a backup. If the volume is lost, the PCs fill a new server again once they have a new link.
- To update: `git pull`, then `docker compose up -d --build`.

## What she notices

She notices what the PC is doing: she yawns when the battery is low or it is past midnight, and pants when the processor has been busy for a while. None of that leaves the PC.

She only counts key presses to know that you are typing, never which keys, and stores nothing about them. On Windows turning the mouse wheel can look like typing to her.

Pet her, feed her, play and study with her, and you become friends, up to best friends after about three weeks. A friend says good morning, comes over to the mouse more often, and has a bow and later a crown to wear. She never likes you less for being away.

The weather comes from [open-meteo.com](https://open-meteo.com). It gets the name of the town you typed once, and after that its place on the map, to about a kilometre, every half hour. Nothing is asked until you type a town.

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
