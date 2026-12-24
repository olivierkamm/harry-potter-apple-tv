#!/bin/sh
# Starts the simulator build on a simulated Apple TV with two made-up, empty game folders and takes a picture: the app
# starts and its menu is on the screen. The games themselves need a real Apple TV (the simulator's GPU is below what
# SDL_GPU needs) and real game files.   sh hpengine/tvos/smoke.sh <HPEngine.app> <output directory>
set -eu
app=$1; out=$2
mkdir -p "$out" "$app/games/HP1/System" "$app/games/HP1/Maps" "$app/games/HP3/System" "$app/games/HP3/Maps"
printf '[Engine.Engine]\nLanguage=int\n' | tee "$app/games/HP1/System/Default.ini" > "$app/games/HP3/System/Default.ini"
: > "$app/games/HP3/System/hppoa.exe"
codesign --force --sign - --timestamp=none "$app"
id=$(xcrun simctl list devices available -j | python3 -c 'import json,sys
for r, ds in sorted(json.load(sys.stdin)["devices"].items(), reverse=True):
    for d in ds:
        if "tvOS" in r and "4K" in d["name"]: print(d["udid"]); sys.exit()
sys.exit("no simulated Apple TV")')
xcrun simctl boot "$id" || :
xcrun simctl bootstatus "$id" -b
xcrun simctl install "$id" "$app"
xcrun simctl launch --stdout="$out/stdout.txt" --stderr="$out/stderr.txt" "$id" org.hpengine.tvos
sleep 25
xcrun simctl io "$id" screenshot "$out/menu.png"
xcrun simctl spawn "$id" launchctl list | grep org.hpengine.tvos | tee "$out/running.txt"
xcrun simctl shutdown "$id" || :
