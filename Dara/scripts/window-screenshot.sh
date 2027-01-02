#!/usr/bin/env bash
# opens the published desktop client, waits for its first page and saves a picture of the screen; the log of the
# window goes next to it. Fails when the program ends by itself, shows no page within a minute or the page is blank.
# Linux needs xvfb and ImageMagick, macOS a user signed in to the desktop.
# Usage (from anywhere): bash Dara/scripts/window-screenshot.sh <folder of the published client> <picture.png>
set -euo pipefail

program="$1/Dara.Clients.Desktop"
picture="$2"
log="${picture%.png}.log"
mkdir -p "$(dirname "$picture")"

# a computer without a screen gets one in memory; there is no graphics card behind it, so the web view draws by itself
if [[ "$(uname)" == Linux && -z "${DISPLAY:-}" ]]; then
  export WEBKIT_DISABLE_COMPOSITING_MODE=1
  exec xvfb-run --auto-servernum --server-args="-screen 0 1280x900x24" bash "$0" "$@"
fi

take_picture() {
  if [[ "$(uname)" == Darwin ]]; then screencapture -x "$picture"; else import -window root "$picture"; fi
}

fail() {
  take_picture || true
  cat "$log"
  echo "$1" >&2
  exit 1
}

"$program" --instance "picture-$$" > "$log" 2>&1 &
window=$!
trap 'kill "$window" 2> /dev/null || true' EXIT

for ((second = 0; second < 60; second++)); do
  grep -q "shows its first page" "$log" && break
  kill -0 "$window" 2> /dev/null || fail "the window ended by itself"
  sleep 1
done
grep -q "shows its first page" "$log" || fail "the window showed no page within a minute"

# the page is in the web view, the system still has to paint it
sleep 3
take_picture
if [[ "$(uname)" == Linux ]] && (($(identify -format %k "$picture") < 20)); then
  fail "the window is blank"
fi
cat "$log"
echo "the picture is in $picture"
