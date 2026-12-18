#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
dmg="$PWD/dist/PeekMat-macOS-universal.dmg"
hdiutil verify "$dmg"
mkdir -p bin
testdir="$(mktemp -d "$PWD/bin/verify.XXXXXXXX")"
mnt="$testdir/mounted"
mkdir "$mnt" "$testdir/Applications"
hdiutil attach -readonly -nobrowse -mountpoint "$mnt" "$dmg"
trap 'hdiutil detach "$mnt"' EXIT
test "$(readlink "$mnt/Applications")" = /Applications
ditto "$mnt/PeekMat.app" "$testdir/Applications/PeekMat.app"
hdiutil detach "$mnt"
trap - EXIT
bash macos/test-bundle.sh "$testdir/Applications/PeekMat.app"
