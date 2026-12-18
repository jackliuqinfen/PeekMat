param([switch] $Test, [switch] $Demo)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw 'Requires Windows x64 with .NET Framework 4.8.' }
$bin = Join-Path $root 'bin'
New-Item -ItemType Directory -Path $bin -Force | Out-Null
$source = @(Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' -File | Sort-Object Name | ForEach-Object FullName)
$flags = @('/nologo','/codepage:65001','/platform:x64','/optimize+','/warn:4','/warnaserror+',
           '/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll',
           "/win32manifest:$root\app.manifest","/win32icon:$root\assets\PeekMat.ico")
& $compiler @flags /target:winexe "/out:$bin\PeekMat.exe" @source
if ($LASTEXITCODE) { throw 'Build failed.' }
Write-Host "Built $bin\PeekMat.exe"
if ($Test) {
    & $compiler @flags /target:exe /main:PeekMat.Tests "/out:$bin\PeekMat.Tests.exe" @source "$root\tests\Tests.cs"
    if ($LASTEXITCODE) { throw 'Test build failed.' }
    & "$bin\PeekMat.Tests.exe"
    if ($LASTEXITCODE) { throw 'Tests failed.' }
}
if ($Demo) {
    & $compiler @flags /target:exe /main:PeekMat.Demo "/out:$bin\PeekMat.Demo.exe" @source "$root\tools\Demo.cs"
    if ($LASTEXITCODE) { throw 'Demo build failed.' }
}
