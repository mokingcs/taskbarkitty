#!/bin/bash
# Makes "Taskbar Kitty.app" for Apple and Intel Macs, and a zip of it. Run it on a Mac with Xcode's command line tools and the .NET SDK.
# Usage: src/TaskbarKitty.Mac/build.sh [output folder]
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
out="${1:-$here/../../dist/mac}"; mkdir -p "$out"; out="$(cd "$out" && pwd)"
cd "$here"
app="$out/Taskbar Kitty.app"
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' TaskbarKitty.Mac.csproj)

rm -rf "$app" "$out/build"
for cpu in arm64 x64; do dotnet publish -c Release -r osx-$cpu -o "$out/build/$cpu" -p:DebugType=none; done
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
lipo -create "$out/build/arm64/TaskbarKitty" "$out/build/x64/TaskbarKitty" -output "$app/Contents/MacOS/TaskbarKitty"

# the Windows icon holds a 256 pixel picture, which is enough for the Mac's too
sips -s format png ../TaskbarKitty/kitty.ico --out "$out/build/icon.png" >/dev/null
mkdir -p "$out/build/kitty.iconset"
for n in 16 32 128 256; do sips -z $n $n "$out/build/icon.png" --out "$out/build/kitty.iconset/icon_${n}x${n}.png" >/dev/null; done
iconutil -c icns "$out/build/kitty.iconset" -o "$app/Contents/Resources/kitty.icns"

cat > "$app/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleIdentifier</key><string>io.github.mokingcs.taskbarkitty</string>
<key>CFBundleName</key><string>Taskbar Kitty</string>
<key>CFBundleExecutable</key><string>TaskbarKitty</string>
<key>CFBundleIconFile</key><string>kitty</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleShortVersionString</key><string>$version</string>
<key>CFBundleVersion</key><string>$version</string>
<key>LSMinimumSystemVersion</key><string>12.0</string>
<key>LSUIElement</key><true/>
<key>NSHighResolutionCapable</key><true/>
</dict></plist>
PLIST

# Not a developer's signature, only the one Apple processors insist on.
codesign --force --sign - "$app"
rm -f "$out/TaskbarKitty-mac.zip"
ditto -c -k --keepParent "$app" "$out/TaskbarKitty-mac.zip"
echo "Made $app"
