#!/bin/bash
# Builds "Demeo Mods Workshop.app" and its zip in build/. Needs a Mac with the Xcode command line tools.
# "build.sh test" adds the hook that runs the automatic test.
set -euo pipefail
cd "$(dirname "$0")"
app="build/Demeo Mods Workshop.app"
[ "${1:-}" = test ] && flags="-D TESTING" || flags=""
rm -rf build
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
for cpu in arm64 x86_64; do
  swiftc -O $flags -target $cpu-apple-macos13.0 -o build/$cpu ./*.swift
done
lipo -create build/arm64 build/x86_64 -output "$app/Contents/MacOS/DemeoModsWorkshop"
cp Info.plist "$app/Contents/"
cp app.icns "$app/Contents/Resources/"
# the page is the one of the Windows app
cp -R ../../Workshop/src/www "$app/Contents/Resources/"
# "-": signed without an Apple account; Apple silicon refuses an app with no signature at all
codesign --force --sign - "$app"
codesign --verify --strict "$app"
ditto -c -k --keepParent "$app" build/DemeoModsWorkshop-Mac.zip
