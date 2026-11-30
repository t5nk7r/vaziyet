# Builds Vaziyet in Release mode, copies it to %LOCALAPPDATA%\Programs\Vaziyet
# and creates Desktop + Start Menu shortcuts. Run again after code changes to update.
# Usage: powershell -ExecutionPolicy Bypass -File tools\install.ps1
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$target = Join-Path $env:LOCALAPPDATA "Programs\Vaziyet"

# Close the running copy so files can be replaced.
# Closing the window only hides it to the tray, so ask the app to exit via its named event
# (removes the tray icon cleanly); fall back to killing it.
try { [System.Threading.EventWaitHandle]::OpenExisting("Local\Vaziyet.Exit").Set() | Out-Null } catch { }
Get-Process Vaziyet -ErrorAction SilentlyContinue | ForEach-Object { $_.WaitForExit(5000) | Out-Null }
Get-Process Vaziyet -ErrorAction SilentlyContinue | Stop-Process -Force

dotnet publish (Join-Path $root "src\Vaziyet.Desktop\Vaziyet.Desktop.csproj") `
    -c Release -r win-x64 --self-contained false `
    -p:PublishSingleFile=true -p:DebugType=none `
    -o $target -nologo -v q
if ($LASTEXITCODE -ne 0) { throw "Publish failed" }

$exe = Join-Path $target "Vaziyet.exe"
$shell = New-Object -ComObject WScript.Shell
$places = @(
    [Environment]::GetFolderPath("Desktop"),
    (Join-Path ([Environment]::GetFolderPath("Programs")) "")
)
foreach ($dir in $places) {
    $lnk = $shell.CreateShortcut((Join-Path $dir "Vaziyet.lnk"))
    $lnk.TargetPath = $exe
    $lnk.WorkingDirectory = $target
    $lnk.IconLocation = "$exe,0"
    $lnk.Description = "Vaziyet - System Monitor"
    $lnk.Save()
}
Write-Host "Installed: $exe"
Write-Host "Shortcuts created on Desktop and Start Menu."
Write-Host "Closing the window keeps Vaziyet in the tray; use the tray menu's Exit to quit."
