# Builds the distributable installer for other people:
#   dist\Vaziyet-win-Setup.exe   (double-click installer, no admin rights, .NET included)
#   dist\Vaziyet-win-Portable.zip (run without installing)
#   plus Velopack release files (for future automatic updates).
# Usage: powershell -ExecutionPolicy Bypass -File tools\pack.ps1 [-Version 0.2.0]
# The version defaults to <Version> in Directory.Build.props. Each release needs a higher version.
param([string]$Version)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

if (-not $Version) {
    $Version = ([xml](Get-Content (Join-Path $root "Directory.Build.props"))).Project.PropertyGroup.Version | Select-Object -First 1
}
Write-Host "Packing Vaziyet $Version"

$publish = Join-Path $root "publish\win-x64"
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }

# Self-contained: the user does not need to install .NET.
dotnet publish (Join-Path $root "src\Vaziyet.Desktop\Vaziyet.Desktop.csproj") `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=false -p:DebugType=none -p:Version=$Version `
    -o $publish -nologo -v q
if ($LASTEXITCODE -ne 0) { throw "Publish failed" }

dotnet tool restore | Out-Null
$env:DOTNET_ROLL_FORWARD = "Major"   # vpk runs on the installed .NET 10 runtime
dotnet vpk pack `
    --packId Vaziyet --packVersion $Version --packTitle "Vaziyet" --packAuthors "Vaziyet" `
    --packDir $publish --mainExe Vaziyet.exe `
    --icon (Join-Path $root "src\Vaziyet.Desktop\Assets\vaziyet.ico") `
    --shortcuts "Desktop,StartMenuRoot" `
    --outputDir (Join-Path $root "dist")
if ($LASTEXITCODE -ne 0) { throw "vpk pack failed" }

# User guide next to the installer
Copy-Item (Join-Path $root "docs\KURULUM.md") (Join-Path $root "dist\KURULUM.md") -Force

Get-ChildItem (Join-Path $root "dist") | Select-Object Name, @{ n = "MB"; e = { [math]::Round($_.Length / 1MB, 1) } }
