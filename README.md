# Taskbar Kitty

A little tabby cat that lives on your Windows 11 taskbar or your Mac's Dock, climbs on your windows and studies with you, and with your friends.

![Every pose with every hat](docs/poses.png)

## New in 1.8.1

- **He walks like a real cat**, with knees, heels and paws that bend, instead of sneaking along with his head down.
- **He runs** when there is something to chase: he gallops, with all four paws off the ground now and then.

## New in 1.8.0

- **A tidier, warmer window.** Every page is in sight, also in a small window. Your cat has [one page](#you-and-your-cat) for playing and friendship, and this week is under the timer.
- **An [alert on your phone](#an-alert-when-the-time-is-up)** when the time is up, through your own server.
- **A fish shop.** Yarn, cushions and hats for your [golden fish](#golden-fish-and-finds), and more ways to earn them.
- **Finds for each season**, and a cheer when you finish what you wanted to.
- **A postcard of your week** to share, and [finds to give](#friends) to your friends.
- **Hide the leaderboard**, only for you.

## New in 1.7.0

- **[Friendship](#you-and-your-cat).** A page for how close you are, with every treat, pet and game, and what you and your friends gave each other.
- **Look after your cat**, if you want to: food, fun, cuddles and three wishes a day.
- **A new page [on your phone](#on-your-phone)**, with your own cat, which sleeps while you study, and today's time for each subject. Update your [server](#your-own-server) to get it.
- **A welcome** the first time you start it, to pick a name, a coat and your subjects.

## New in 1.6.0

- **Rounds.** Study in a few stretches with breaks in between, on all your PCs at once.
- **To-dos and exams** for each subject, and sessions you can change, remove or add afterwards.
- **[Study together](#friends).** Start a session your friends can join, share a goal for the week, or study without being seen.
- **[On your phone](#on-your-phone).** Start and stop the timer there, through your own server.
- **Rain, a fireplace or purring** while you study.
- **In the taskbar and the Dock.** The window opens when you start the app again, and says at the bottom right whether you have the latest version.
- **A keyboard shortcut** to start and stop, a **calm** cat, playing without a mouse, your study time as a file, and a coat and hat for the second cat.

Versions 1.1.0 and newer on Windows, and 1.3.0 and newer on a Mac, [update by themselves](#updates) and keep everything you had. If you run a [server](#your-own-server), update that by hand, and first. Everybody with a link to it sees each other's cat, subject and study time, unless you switch that off.

![The Friends page, with who is studying and the leaderboard](docs/friends.png)

## Install

1. Put `TaskbarKitty.exe` somewhere it can stay, such as Documents.
2. Double-click it. If Windows says it "protected your PC", choose **More info**, then **Run anyway**. It says that because the app isn't signed.
3. The cat says hello in his window. Give him a name, add your subjects, and switch on **Start with Windows** to have him back after every restart. All of it can be changed later, under **Looks** and **Settings**.

There is nothing else to install: the window uses Microsoft Edge WebView2, which is part of Windows 11. He doesn't need admin rights.

## On a Mac

It needs macOS 12 or later, on an Apple or Intel processor.

1. Unzip `TaskbarKitty-mac.zip` and move **Taskbar Kitty** to Applications.
2. Open it. macOS stops it the first time because the app isn't signed: go to **System Settings** > **Privacy & Security** and choose **Open Anyway**.

He sits on top of the Dock, and his menu is under the cat in the menu bar. Everything works as below, and from version 1.3.0 on he updates by himself too, as long as he is in Applications. Download the new version by hand once if you have 1.2.0.

## Updates

He looks for a new release on GitHub shortly after he starts and every few hours after that, checks the download against GitHub's checksum, and restarts as the new version. He then says so once near the clock; click the message to read what changed. Switch off **Settings** > **Update automatically** to stop that. **Check now**, at the bottom right of the window, looks right away, and also works when that is off. Without the internet everything else still works. Versions 1.0.0 and older can't do this: download the new exe once by hand.

## Things to do

- **Click** him to pet him.
- **Drag** him to pick him up, then let go to drop or throw him. From high up he floats back down in his basket, under a little parachute.
- **Right-click** him, or his icon near the clock, for the menu: start or stop studying, give a treat, play, set a reminder, or hide him for a while.
- **Open Taskbar Kitty**, in that menu, for everything else. Starting the app again while he is there opens it too. The window has its own button in the taskbar, or icon in the Dock, for as long as it is open.

| In the window | What is there |
| --- | --- |
| **Timer** | Your subjects, each with today's time, a to-do list and the date of the exam, and this week in bars. See [Studying](#studying). |
| **Your cat** | Pet him, feed him and play with him, also with only the keyboard. How close you are, what you did together, and the treats you and your friends sent each other. See [You and your cat](#you-and-your-cat). |
| **Friends** | Who else on your server is studying, studying together, a goal for the week, a leaderboard, and treats and finds to send. See [Friends](#friends). |
| **Stats** | What you studied by day, week or month, sessions to put right, a plan for the week, a postcard of your week, and **Save as a file** for Excel or Google Sheets. |
| **Finds and diary** | The things he can find for you, all year and in each season, swapping the spare ones, and how his days were. |
| **Fish shop** | Yarn, cushions and hats for your golden fish. See [Golden fish and finds](#golden-fish-and-finds). |
| **Looks** | The cat's name, male or female, one of five coats or a cat of your own, hat, and a slider for the size. A second cat has a coat and a hat of its own. |
| **Settings** | A basket or a cardboard box, a second cat, a calm cat that doesn't run, climb or pounce, a keyboard shortcut to start and stop, sounds, rain, a fire or purring while you study, whether friends see you study, quiet times, clothes for the weather, updates and your server. |

The sounds are of [real cats](src/TaskbarKitty/Cat/sounds/README.txt), with thanks to Joseph Sardin of BigSoundBank and Kerzoven. They are off until you switch them on. So are the rain and the fire, which the app makes itself.

## Studying

![The Timer page, with a subject running](docs/timer.png)

Add your subjects under **Timer**, and press play next to one. The **Stopwatch** counts up until you stop, for at most 3 hours. The **Countdown** runs for as long as you choose. **Rounds** are a few countdowns with a break after each, 4 of 25 minutes to begin with; they go on by themselves, and you can skip a break or stop at any time. Say what you want to finish if you like. The cat sleeps meanwhile. You can still pet him, feed him and play with him: he wakes up for it, and goes back to sleep afterwards. Press play next to another subject to go straight on with that one.

When you stop, or the time is up:

- the cat asks if you finished what you wanted to: yes, partly or not yet. For a yes he runs around for joy, and a session of 15 minutes or more earns one more golden fish.
- from 15 minutes on you earn a golden fish, with one for every 25 minutes, and get something the cat found: a button, a feather, or with luck something rare.
- there is a break of 5 minutes, or 10 after 50 minutes of work, in which the cat wants to play.

Everything from 1 minute on counts for your totals. Time in which the PC was off or asleep doesn't. A new day starts at 5:00, so a late evening belongs to the day it began on.

Click a subject for its **to-do list** and its **exam**. Press play next to something to do and it becomes what you want to finish: say yes afterwards, and it is ticked off. What isn't done simply stays. In the last week before an exam he mentions it once a day, and on the day he wishes you luck.

Forgot to stop? If you hadn't touched the PC for a while, he offers the time you last did. Under **Stats** > **Day** you can change or remove a session, or add one you forgot. He keeps the fish he earned.

**Stats** > **Plan for the week** is for a number of days, not a streak. A day with 15 minutes counts, and the week that goes as planned brings you a find you don't have yet, the rarest first. You never hear about a day you missed.

**Stats** > **Make a postcard** draws your week with your cat on it, and with whatever he found this season. Choose what he says and whether your subjects show, and copy it into a chat or save it as a picture. It is made on your PC and goes nowhere by itself. What you wanted to finish is never on it.

## Golden fish and finds

Golden fish come from studying: one from 15 minutes on and one for every 25 minutes, one more when you finish what you wanted to, and three more at 10, 25, 50 and 100 hours and every 50 hours after that. What you did before counts too. Give them to him to eat, after which he runs around, or spend them in the **Fish shop**: yarn in other colours, cushions for his basket, a flower wreath and a graduate's cap. What you buy is yours for good, on all your PCs.

He finds twelve things all year round, and three more in each season: look for the snowflake before the end of February. Three spare ones can be swapped for something he hasn't found yet, or for a golden fish when nothing is missing. One of each always stays.

## You and your cat

**Your cat** is where you pet him, feed him and play with him. It shows how close the two of you are and how far it is to the next step. After best friends there are two more steps, and ten golden fish every time you get that much closer again. It counts the treats, golden fish, pets and games you gave him. Treats, pets and games are counted from the first version that has this page.

Switch on **Look after him**, there or under **Settings**, and he gets hungry, bored and cuddly while you are at the PC. He asks once when he needs something. He also has three wishes a day, and when all three come true he finds you something. It pauses while you study or are away, and you never lose anything by it. It is off until you want it.

With a [server](#your-own-server) you grow closer to your friends too: from new friends to pals, good friends and best friends. Every treat you send or get counts, and a session you finish together counts for three. Your own PCs share all of these counts; how hungry he is stays on each PC.

## Friends

With a [server](#your-own-server) you can study together. Paste your link under **Friends**, and you see everybody else who has one:

- who is studying, what subject, and for how long
- a leaderboard for today and for this week, with a crown for the most time. **Hide the leaderboard** takes it away, only for you; **Settings** > **Leaderboard** brings it back
- up to four of their cats, asleep on your taskbar near the clock while their people study. Rest the mouse on one to see whose it is. **Settings** > **Friends' cats come over** switches that off.

**Send a treat** and their cat gets it in the next break. **Give a find** sends one of your spare ones instead; the last one of a kind always stays with you, and so does one that can't be delivered. This needs a server that is up to date. A friend with an older version of the app sees a treat, and the find is there once they update. **Nudge** somebody who isn't studying, once an hour at most, and their cat meows at them.

**Study together**: choose how long, and everybody gets a message and can join. It starts after two minutes, with the same time and the same break for everybody, and your cats lie close together. Leaving early is fine.

**This week, all of us** is a goal in hours that everybody's time adds to. It shows the total, not who did how much. When you get there, every cat finds the same thing.

They see the same of you: your name on the server, your cat's name and looks, your subject and your study time. What you want to finish is not shown to them. Of a cat you drew yourself, they see the tabby. Switch off **Settings** > **Show friends when I study** and they see your cat, but not that you study, what, or how long. Your time doesn't count for the week's goal then.

## On your phone

Open your link in your phone's browser to start and stop the timer there, and to see today's time for each subject and who is studying. Your cat is there too, in its own coat and hat, and sleeps while you study, like the cats at home. A cat you drew yourself shows as the tabby. Add the page to your home screen to have it at hand. The phone has to be able to reach the server: in the same house, over Tailscale, or over `https://`.

### An alert when the time is up

Switch on **Alert when the time is up** at the bottom of the page, and your phone tells you when a countdown is over, also when the page is closed and when you started it on a PC. It isn't for the stopwatch, or for one you stop yourself.

Browsers only allow this for a page that comes over `https://`. With [Tailscale](https://tailscale.com) on the server and on your phone, this makes such an address, and says which:

```bash
tailscale serve --bg 8080
```

Open that address on your phone, with the `#` and the key from your own link behind it. On an iPhone, first add the page to your home screen, and open it from there.

The alert goes through the push service of your phone's browser, such as Apple's or Google's. It is empty: they learn that there was one, not what you study or who you are. Without the alert, nothing goes there.

## Your own server

It keeps your PCs the same and shows you your friends. One timer runs on all your PCs: start it on one and stop it on another, and it counts once. What you achieve is the same everywhere too: study sessions with their subjects and goals, to-do lists, exams, finds, fish and friendship. His looks, name and settings, the reminders and the week's plan stay on each PC. This goes through a small server of your own, at home for instance, and nowhere else, apart from the empty [alerts](#an-alert-when-the-time-is-up) if you want them. Without one everything stays on the PC.

You need Docker on the server:

```bash
git clone https://github.com/mokingcs/taskbarkitty
cd taskbarkitty/src/TaskbarKitty.Server
echo "KITTY_URL=http://192.168.1.10:8080" > .env      # how your PCs reach this server
docker compose up -d --build
docker compose exec kitty dotnet TaskbarKitty.Server.dll add sam
```

The last line makes a link for one person. On each PC, paste it under **Friends**. **Settings** > **Your server** then shows when he last synced. He works without the server too, and catches up when it is back.

- The link works like a password: whoever has it can read and add to your progress. `add sam` again makes a new link and stops the old one, `remove sam` only stops it, and `list` shows who there is.
- Everyone with a link sees each other under [Friends](#friends): make one only for people who should. For separate groups, run a server for each. The app shows nobody what somebody else wants to finish, but whoever runs the server can read its files.
- Plain `http://` is only accepted for a server at home or on Tailscale. To reach it from anywhere else, use Tailscale, or put a reverse proxy with `https://` in front of it. Don't open port 8080 to the internet.
- Everything is in the volume `kittysync_kitty`: `people.txt` two small text files for each person, and `alerts.key`, which signs the alerts. Stop the server before you put back a backup. If the volume is lost, the PCs fill a new server again once they have a new link.
- To update: `git pull`, then `docker compose up -d --build`. Update the server before the cats: they still sync with an older one, but some things, such as friends, to-dos on all your PCs or a goal for the week, wait until then.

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
bash tools/test-phone.sh preview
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
3. Replace each drawing with the new cat's, keeping each drawing's place, size and facing. The whole picture can be larger or smaller, up to 4 times as wide and high, as long as it keeps its shape. The hats and eyelids are in the same picture. Save as an 8-bit RGBA PNG.
4. Choose the new cat under **Looks**. If something is wrong with the picture, a message says what.

To put a cat in the app for everyone, add the picture to `src/TaskbarKitty/Cat/cats` instead, run the check above, look at `preview/tricks.png` and build.

## Release

Raise `<Version>` in both `TaskbarKitty.csproj` and `TaskbarKitty.Mac.csproj`, build, and publish a GitHub release tagged `v` plus that version with `TaskbarKitty.exe` and `TaskbarKitty-mac.zip` attached. The two must match: a cat won't take an exe that isn't newer than itself. Every installed copy picks it up, so only release what you've tried.

## Licence

Taskbar Kitty is under the [MIT licence](LICENSE): use, change and share it, as long as you keep the notice. The [sounds](src/TaskbarKitty/Cat/sounds/README.txt), the lettering and WebView2 have licences of their own.

## Thanks

The window's lettering is [Nunito](src/TaskbarKitty/Cat/app/nunito-OFL.txt), under the SIL Open Font License. On Windows the window is shown by [Microsoft Edge WebView2](src/TaskbarKitty/WebView2-LICENSE.txt).
