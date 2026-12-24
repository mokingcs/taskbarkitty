# Taskbar Kitty

A little cat, drawn hair by hair, that sits on top of the Windows 11 taskbar.

![Every pose in every coat](docs/poses.png)

## Install

1. Put `TaskbarKitty.exe` somewhere it can stay, such as Documents.
2. Double-click it. If Windows says it "protected your PC", choose **More info**, then **Run anyway**. It says that because the app isn't signed.
3. Right-click the cat and tick **Start with Windows** to have her back after every restart.

There is nothing else to install. She doesn't need admin rights or the internet.

## Things to do

- **Click** her to pet her.
- **Drag** her to pick her up, then let go to drop or throw her. From high up she opens a little parachute and floats back down to the taskbar.
- **Right-click** her, or her icon near the clock, for naps, walks, coat, size and quit. **Real tabby** is the most lifelike coat, modelled on a real cat.

Left alone she sits, watches the mouse, wanders, washes and sleeps. She hides while a game or video is full screen, and wears a Santa hat in December.

She lives on the main screen, with the taskbar at the bottom.

## Remove

Untick **Start with Windows**, choose **Quit**, then delete the exe.

## Build

Needs a recent .NET SDK. Works on Windows, macOS and Linux:

```bash
dotnet build src/TaskbarKitty -c Release -o dist
```

Check her behaviour and redraw the pictures (needs .NET 11):

```bash
dotnet run --project tools/Preview -- preview src/TaskbarKitty/kitty.ico
```
