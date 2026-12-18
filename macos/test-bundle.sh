#!/bin/bash
set -euo pipefail
app="$1"
test -d "$app"
for file in MacOS/PeekMat Frameworks/PeekMatCore.dylib; do
  lipo -verify_arch arm64 x86_64 "$app/Contents/$file"
done
codesign --verify --deep --strict --verbose=2 "$app"
codesign -dvv "$app" 2>&1 | grep -E 'Identifier|Signature|TeamIdentifier'
test -s "$app/Contents/Resources/PeekMat.icns"
test -s "$app/Contents/Resources/dotnet-ThirdPartyNotices.txt"
python3 - "$app" <<'PY'
import os, pathlib, platform, subprocess, sys, tempfile, uuid
identifier = str(uuid.uuid4())
marker = pathlib.Path(tempfile.gettempdir()) / ("PeekMat-smoke-" + identifier)
print("Launching installed app on", platform.machine(), platform.mac_ver()[0], flush=True)
subprocess.run(["/usr/bin/open", "-n", "-W", sys.argv[1], "--args", "--smoke-test", identifier],
               check=True, timeout=45)
report = marker.read_text()
marker.unlink()
print(report)
if not report.startswith("PASS "):
    raise SystemExit("Bundle verification failed")
PY
