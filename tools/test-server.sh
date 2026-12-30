#!/usr/bin/env bash
# Starts the real sync server and lets two PCs find each other through it. With "docker" it tests the image people run at home.
set -euo pipefail
cd "$(dirname "$0")/.."
export KITTY_URL=http://127.0.0.1:18080
work=$(mktemp -d); server=
if [ "${1:-}" = docker ]; then
  docker build -q -t kitty-test -f src/TaskbarKitty.Server/Dockerfile src
  start() { docker rm -f kitty-test >/dev/null 2>&1 || true; docker run -d --name kitty-test --read-only --tmpfs /tmp --cap-drop ALL -e KITTY_URL -v kitty-test:/data -p 127.0.0.1:18080:8080 kitty-test >/dev/null; }
  stop() { docker rm -f kitty-test >/dev/null 2>&1 || true; }
  tell() { docker exec kitty-test dotnet TaskbarKitty.Server.dll "$@"; }
  trap 'stop; docker volume rm kitty-test >/dev/null 2>&1 || true; rm -rf "$work"' EXIT
else
  dotnet build src/TaskbarKitty.Server -c Release -o "$work/server" -v quiet --nologo
  export KITTY_DATA="$work/data"
  start() { ASPNETCORE_URLS=$KITTY_URL dotnet "$work/server/TaskbarKitty.Server.dll" & server=$!; }
  stop() { [ -z "$server" ] || { kill "$server" 2>/dev/null || true; wait "$server" 2>/dev/null || true; server=; }; }
  tell() { dotnet "$work/server/TaskbarKitty.Server.dll" "$@"; }
  trap 'stop; rm -rf "$work"' EXIT
fi
ready() { for _ in $(seq 60); do curl -fs $KITTY_URL/ >/dev/null 2>&1 && return; sleep .5; done; echo "FAIL: the server doesn't start"; exit 1; }
code() { curl -s -o /dev/null -w '%{http_code}' "$@"; }
check() { if [ "$2" = "$3" ]; then echo "ok: $1"; else echo "FAIL: $1 (got $2, not $3)"; exit 1; fi; }

start; ready
sam=$(tell add sam | tail -1); alex=$(tell add alex | tail -1)
check "makes links" "${sam%%#*}" "$KITTY_URL"
check "knows who there is" "$(tell list | sort | tr '\n' ' ')" "alex sam "
check "takes no strangers" "$(code -X POST $KITTY_URL/v1/sync)" 401
check "nor a wrong key" "$(code -X POST -H "Authorization: Bearer 0000000000000000000000000000000000000000" $KITTY_URL/v1/sync)" 401
check "nor nonsense" "$(code -X POST -H "Authorization: Bearer ${sam#*#}" --data-binary 'hello' $KITTY_URL/v1/sync)" 400
check "nor too much of it" "$(head -c 5000000 /dev/zero | code -X POST -H "Authorization: Bearer ${sam#*#}" --data-binary @- $KITTY_URL/v1/sync | cut -c1)" 4
dotnet run --project tools/Preview -- --sync "$sam" "$alex"
# a phone
phone() { curl -s -X POST -H "Authorization: Bearer ${alex#*#}" --data-binary "$(printf '60\n%s\n%s\n%s' "$1" "${2:-}" "${3:-}")" $KITTY_URL/v1/phone; }
check "has a page for a phone" "$(curl -s $KITTY_URL/ | grep -c '<title>Taskbar Kitty</title>') $(code $KITTY_URL/phone.png)" "1 200"
check "and draws its cat" "$(curl -s "$KITTY_URL/cat.png?look=Ginger&hat=1&asleep=1" | head -c 4 | tail -c 3) $(code "$KITTY_URL/cat.png?look=../x&hat=99") $(code $KITTY_URL/nunito.woff2)" "PNG 200 200"
check "and what shows an alert there" "$(curl -s -o /dev/null -w '%{http_code} %{content_type}' $KITTY_URL/alert.js) $(phone look | grep -c '"alerts":"B[A-Za-z0-9_-]\{86\}"')" "200 text/javascript 1"
check "which rings nowhere else" "$(code -X POST -H "Authorization: Bearer ${alex#*#}" --data-binary "$(printf '60\nalert\nhttp://127.0.0.1/')" $KITTY_URL/v1/phone)" 400
check "but tells a phone without a key nothing" "$(code -X POST --data-binary "$(printf '60\nlook')" $KITTY_URL/v1/phone)" 401
check "nor takes nonsense from one" "$(code -X POST -H "Authorization: Bearer ${alex#*#}" --data-binary 'hello' $KITTY_URL/v1/phone)" 400
check "starts from a phone" "$(phone start 25 Maths | grep -o '"running":true,.*"subject":"Maths"' | grep -c .)" 1
stop; start; ready
check "still runs after a restart" "$(phone look | grep -c '"running":true')" 1
check "and stops" "$(phone stop | grep -c '"running":false')" 1
stop; start; ready
dotnet run --project tools/Preview -- --synced "$sam"
new=$(tell add sam | tail -1)
check "a new link stops the old one" "$(code -X POST -H "Authorization: Bearer ${sam#*#}" $KITTY_URL/v1/sync)" 401
dotnet run --project tools/Preview -- --synced "$new"
tell remove sam
check "and a removed one is gone" "$(code -X POST -H "Authorization: Bearer ${new#*#}" $KITTY_URL/v1/sync)" 401
echo "server passed"
