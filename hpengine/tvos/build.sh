#!/bin/sh
# Apple TV build (macOS with Xcode 27.2 and the .NET SDK of global.json below). No game files, no signing: the result is
# an unsigned .ipa; tools/tvos/Pridat-hry.ps1 adds the player's own games and a sideloader signs it.
#   sh hpengine/tvos/build.sh <output directory> [tvos-arm64|tvossimulator-arm64]
set -eu
out=$1
rid=${2:-tvos-arm64}
repo=$(CDPATH= cd -- "$(dirname -- "$0")/../.." && pwd)
work="$repo/.artifacts/tvos"
mkdir -p "$work" "$out"
out=$(CDPATH= cd -- "$out" && pwd)

framework="$work/SDL3.xcframework"
if [ ! -f "$framework/Info.plist" ]; then
    archive="$work/SDL3-3.4.16.dmg"
    curl -fsSL --retry 3 https://github.com/libsdl-org/SDL/releases/download/release-3.4.16/SDL3-3.4.16.dmg -o "$archive"
    printf '%s  %s\n' 675660a9e457239af615f9e41f788612168d1639b9d2eda2957e8dace26687fd "$archive" | shasum -a 256 -c
    mnt=$(mktemp -d "$work/mnt.XXXXXX")
    hdiutil attach "$archive" -mountpoint "$mnt" -nobrowse -readonly -quiet
    ditto "$(find "$mnt" -name SDL3.xcframework -type d -print -quit)" "$framework"
    hdiutil detach "$mnt" -quiet
fi

cd "$repo"
dotnet build hpengine/HPEngine.csproj -c Release -r "$rid" -p:BuildForTvos=true \
    -p:SdlIosFramework="$framework" -p:EnableCodeSigning=false -o "$work/app-$rid"
app="$work/app-$rid/HPEngine.app"
test -f "$app/Info.plist"
test -f "$app/Frameworks/SDL3.framework/SDL3"
test -f "$app/Assets.car"
xcrun vtool -show-build "$app/HPEngine"

rm -rf "$work/stage"
if [ "$rid" = tvos-arm64 ]; then
    mkdir -p "$work/stage/Payload"
    ditto --noextattr --noqtn "$app" "$work/stage/Payload/HPEngine.app"
    rm -f "$out/HPEngine-tvOS.ipa"
    (cd "$work/stage" && zip -qry "$out/HPEngine-tvOS.ipa" Payload)
    ls -l "$out/HPEngine-tvOS.ipa"
else
    ditto --noextattr --noqtn "$app" "$out/HPEngine.app"
    find "$out/HPEngine.app" \( -name '*.dylib' -o -name '*.framework' \) -prune -print | while IFS= read -r item; do
        codesign --force --sign - --timestamp=none "$item"
    done
fi
