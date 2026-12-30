#!/usr/bin/env bash
# Tests her window in Chrome, wide and narrow. Needs the folder that tools/Preview wrote its pictures to.
set -euo pipefail
folder=$(cd "${1:-preview}" && pwd); here=$(cd "$(dirname "$0")" && pwd)
chrome=${CHROME:-$(command -v google-chrome || command -v chromium || echo "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome")}
{ cat "$folder/app.html"; echo "<script>"; cat "$here/page.test.js"; echo "</script>"; } > "$folder/app-test.html"
profile=$(mktemp -d); trap 'rm -rf "$profile"' EXIT
for size in 1120,740 600,740 500,460; do
  "$chrome" --headless --disable-gpu --no-first-run --user-data-dir="$profile" --window-size=$size --virtual-time-budget=20000 --dump-dom "file://$folder/app-test.html" 2>/dev/null \
    | sed -n '/<pre id="result">/,/<\/pre>/p' | sed 's/<[^>]*>//g' > "$folder/page-$size.txt" || true
  echo "== $size"; cat "$folder/page-$size.txt"
  grep -q "PAGE PASSED" "$folder/page-$size.txt"
done
for view in timer bond welcome friends stats finds shop looks settings; do
  "$chrome" --headless --disable-gpu --no-first-run --user-data-dir="$profile" --window-size=1120,740 --virtual-time-budget=3000 --screenshot="$folder/app-$view.png" "file://$folder/app.html#$view" 2>/dev/null
done
