#!/usr/bin/env bash
# Tests the page for a phone in Chrome, with a made-up server behind it, and takes pictures of it.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd); mkdir -p "${1:-preview}"; folder=$(cd "${1:-preview}" && pwd); page="$here/../src/TaskbarKitty.Server"
chrome=${CHROME:-$(command -v google-chrome || command -v chromium || echo "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome")}
profile=$(mktemp -d); trap 'rm -rf "$profile"' EXIT
cp "$page/phone.png" "$folder/phone.png"; cp "$page/../TaskbarKitty/Cat/app/nunito.woff2" "$folder/"
# The server draws the cat. Without one, any cat will do.
[ -e "$folder/cat.png" ] || cp "$page/phone.png" "$folder/cat.png"
{ sed '/<script>/,$d' "$page/phone.html"; echo "<script>"; cat "$here/phone.test.js"; echo "</script>"; sed -n '/<script>/,$p' "$page/phone.html"; } > "$folder/phone-test.html"
run() { "$chrome" --headless --disable-gpu --no-first-run --user-data-dir="$profile" --virtual-time-budget=5000 "$@" 2>/dev/null; }
run --dump-dom "file://$folder/phone-test.html#test" | sed -n '/<pre id="result">/,/<\/pre>/p' | sed 's/<[^>]*>//g' > "$folder/phone.txt" || true
cat "$folder/phone.txt"; grep -q "PHONE PASSED" "$folder/phone.txt"
# Chrome's own window doesn't get as narrow as a phone, so the page goes in a frame.
for view in idle running; do
  [ ! -e "$folder/cat-$view.png" ] || cp "$folder/cat-$view.png" "$folder/cat.png"
  echo "<body style='margin:0'><iframe src='phone-test.html#$view' style='border:0;width:390px;height:760px'></iframe>" > "$folder/phone-frame.html"
  run --window-size=500,760 --screenshot="$folder/phone-$view.png" "file://$folder/phone-frame.html"
done
