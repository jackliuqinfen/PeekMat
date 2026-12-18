param([string] $WixBin)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$bin = Join-Path $root 'bin'
$dist = Join-Path $root 'dist'
$exe = Join-Path $bin 'PeekMat.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw 'Run .\build.ps1 -Test before packaging.' }
$version = (Get-Item -LiteralPath $exe).VersionInfo.FileVersion -replace '\.0$',''
$manifest = [xml](Get-Content -LiteralPath "$root\app.manifest" -Raw)
if ($manifest.assembly.assemblyIdentity.version -ne "$version.0") { throw 'Build and manifest versions differ.' }
New-Item -ItemType Directory -Force -Path $dist | Out-Null
if (-not $WixBin) {
    $zip = Join-Path $bin 'wix314-binaries.zip'
    $WixBin = Join-Path $bin 'wix314'
    $url = 'https://github.com/wixtoolset/wix3/releases/download/wix3141rtm/wix314-binaries.zip'
    if (-not (Test-Path -LiteralPath $zip)) {
        Invoke-WebRequest -Uri $url -OutFile $zip -UseBasicParsing
    }
    if ((Get-FileHash -LiteralPath $zip).Hash -ne '6AC824E1642D6F7277D0ED7EA09411A508F6116BA6FAE0AA5F2C7DAA2FF43D31') {
        throw 'Unexpected WiX Toolset archive. Check the source and hash.'
    }
    Expand-Archive -LiteralPath $zip -DestinationPath $WixBin -Force
}
$WixBin = (Resolve-Path -LiteralPath $WixBin).Path
$license = [IO.File]::ReadAllText("$root\LICENSE").Trim()
$license = $license.Replace('\','\\').Replace('{','\{').Replace('}','\}') -replace '\r?\n','\par '
[IO.File]::WriteAllText("$bin\license.rtf", "{\rtf1\ansi\deff0{\fonttbl{\f0 Segoe UI;}}\f0\fs18 $license}", [Text.Encoding]::ASCII)
& "$WixBin\candle.exe" -nologo -wx "-dVersion=$version" "-dRoot=$root" -out "$bin\PeekMat.wixobj" "$PSScriptRoot\PeekMat.wxs"
if ($LASTEXITCODE) { throw 'WiX compilation failed.' }
# The shared LocalAppData\Programs parent must survive removal, even when empty (ICE64).
# This package exclusively supports per-user installs (ICE91).
& "$WixBin\light.exe" -nologo -wx -sice:ICE64 -sice:ICE91 -ext "$WixBin\WixUIExtension.dll" -spdb -out "$dist\PeekMat-win-x64.msi" "$bin\PeekMat.wixobj"
if ($LASTEXITCODE) { throw 'MSI linking failed.' }
Compress-Archive -LiteralPath @($exe,"$root\LICENSE","$root\docs\QuickStart.txt") -DestinationPath "$dist\PeekMat-win-x64.zip" -Force
Get-FileHash -LiteralPath "$dist\PeekMat-win-x64.msi","$dist\PeekMat-win-x64.zip" | Format-List Hash,Path
