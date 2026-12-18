#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
mode="${1:---run}"
case "$mode" in
  --run|--package|--verify) ;;
  *) echo "Use --run, --verify or --package" >&2; exit 2 ;;
esac
mkdir -p bin dist
build="$(mktemp -d "$PWD/bin/build.XXXXXXXX")"
app="$build/PeekMat.app"
contents="$app/Contents"
res="$contents/Resources"
mkdir -p "$contents/MacOS" "$contents/Frameworks" "$res"
cp macos/Info.plist "$contents/"
cp LICENSE macos/QuickStart.txt "$res/"
plutil -lint "$contents/Info.plist"
iconset="$build/PeekMat.iconset"
mkdir -p "$iconset"
for size in 16 32 128 256 512; do
  for mult in 1 2; do
    suffix=""
    if [[ $mult == 2 ]]; then suffix="@2x"; fi
    sips -z "$((size*mult))" "$((size*mult))" assets/PeekMat-1024.png \
      --out "$iconset/icon_${size}x$size$suffix.png" >/dev/null
  done
done
iconutil -c icns -o "$res/PeekMat.icns" "$iconset"
dotnet run --project macos/Tests/Tests.csproj -c Release
# Ship the runtime's license and notices alongside the project's MIT license.
sdkroot="$(dotnet --list-sdks | tail -1 | sed -E 's/^.*\[(.*)\/sdk\]$/\1/')"
for file in LICENSE.txt ThirdPartyNotices.txt; do
  note="$(find "$sdkroot" -maxdepth 1 -iname "$file" -type f -print -quit)"
  if [[ -z "$note" ]]; then echo "Missing .NET notice $file" >&2; exit 1; fi
  cp "$note" "$res/dotnet-$file"
done
export MACOSX_DEPLOYMENT_TARGET=14.0
for cpu in arm64 x86_64; do
  rid=osx-arm64
  if [[ "$cpu" == x86_64 ]]; then rid=osx-x64; fi
  out="$build/$cpu"
  dotnet publish macos/Core/PeekMatCore.csproj -c Release -r "$rid" -o "$out"
  dylib="$out/PeekMatCore.dylib"
  test -f "$dylib"
  install_name_tool -id '@rpath/PeekMatCore.dylib' "$dylib"
  xcrun clang -arch "$cpu" -mmacosx-version-min=14.0 -Os -fobjc-arc -fblocks -Wall -Wextra \
    -Wno-unused-parameter -Wno-deprecated-declarations -Wno-incompatible-pointer-types \
    macos/App.m macos/Wallpaper.m macos/Smoke.m "$dylib" \
    -framework Cocoa -framework Carbon -framework QuartzCore -framework ImageIO \
    -framework UniformTypeIdentifiers -Wl,-rpath,@executable_path/../Frameworks \
    -o "$out/PeekMat"
done
for component in MacOS/PeekMat Frameworks/PeekMatCore.dylib; do
  file="$(basename "$component")"
  lipo -create "$build/arm64/$file" "$build/x86_64/$file" -output "$contents/$component"
  lipo -verify_arch arm64 x86_64 "$contents/$component"
  lipo -info "$contents/$component"
done
codesign --force --sign - --timestamp=none "$contents/Frameworks/PeekMatCore.dylib"
codesign --force --sign - --timestamp=none "$app"
codesign --verify --deep --strict --verbose=2 "$app"
otool -L "$contents/MacOS/PeekMat"
case "$mode" in
  --run) open -n "$app" ;;
  --verify) bash macos/test-bundle.sh "$app" ;;
  --package)
    mkdir "$build/stage"
    ditto "$app" "$build/stage/PeekMat.app"
    ln -s /Applications "$build/stage/Applications"
    cp macos/QuickStart.txt "$build/stage/Read Me.txt"
    dmg="$PWD/dist/PeekMat-macOS-universal.dmg"
    hdiutil create -ov -volname PeekMat -srcfolder "$build/stage" -format UDZO -fs HFS+ "$dmg"
    hdiutil verify "$dmg"
    shasum -a 256 "$dmg"
    ;;
esac
