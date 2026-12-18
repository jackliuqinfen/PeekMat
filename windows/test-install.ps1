# For an isolated Windows test account only. Never take over an existing installation.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$msi = Join-Path $root 'dist\PeekMat-win-x64.msi'
$exe = Join-Path $env:LOCALAPPDATA 'Programs\PeekMat\PeekMat.exe'
$link = Join-Path ([Environment]::GetFolderPath('Programs')) 'PeekMat.lnk'
if ((Test-Path (Split-Path $exe)) -or (Test-Path $link) -or (Get-Process -Name PeekMat -ErrorAction SilentlyContinue)) {
    throw 'PeekMat already exists. Use an empty test account.'
}
function Invoke-PeekMatInstaller([string] $verb) {
    $log = Join-Path $root "bin\msi-$verb.log"
    $p = Start-Process -FilePath msiexec.exe -ArgumentList "/$verb ""$msi"" /qn /norestart /L*v ""$log""" -PassThru -Wait -WindowStyle Hidden
    if ($p.ExitCode -ne 0) {
        Select-String -Path $log -Pattern 'Return value 3|Error [0-9]+' -Context 3,1
        throw "msiexec failed with code $($p.ExitCode)"
    }
}
$portable = Join-Path $root 'bin\portable'
Expand-Archive -LiteralPath "$root\dist\PeekMat-win-x64.zip" -DestinationPath $portable -Force
$expected = (Get-FileHash "$root\bin\PeekMat.exe").Hash
if ((Get-FileHash "$portable\PeekMat.exe").Hash -ne $expected) { throw 'Portable executable changed.' }
Invoke-PeekMatInstaller 'i'
try {
    if ((Get-FileHash $exe).Hash -ne $expected) { throw 'Installed executable changed.' }
    $version = (Get-ItemProperty -LiteralPath 'HKCU:\Software\PeekMat').InstalledVersion
    if ("$version.0" -ne (Get-Item -LiteralPath $exe).VersionInfo.FileVersion) { throw 'Version mismatch.' }
    $target = (New-Object -ComObject WScript.Shell).CreateShortcut($link).TargetPath
    if ($target -ne $exe) { throw 'Start menu shortcut is missing or points to another executable.' }
    $app = Start-Process -FilePath $target -PassThru -WindowStyle Hidden
    Start-Sleep -Seconds 3
    if ($app.HasExited) { throw 'PeekMat exited early.' }
    Start-Process -FilePath $exe -ArgumentList '--quit' -Wait -WindowStyle Hidden
    if (-not $app.WaitForExit(10000) -or $app.ExitCode -ne 0) { throw 'Could not close the installed app cleanly.' }
    Write-Host "Installed app $version launched and quit. SHA-256 $expected"
} finally {
    if ($app -and -not $app.HasExited) { $app.Kill(); $app.WaitForExit() }
    Invoke-PeekMatInstaller 'x'
}
if ((Test-Path $exe) -or (Test-Path $link)) { throw 'Uninstall left an executable or shortcut.' }
Write-Host 'PASS portable ZIP, MSI, Start menu, launch, quit and uninstall.'
