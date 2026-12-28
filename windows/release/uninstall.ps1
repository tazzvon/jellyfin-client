$ErrorActionPreference = "SilentlyContinue"
$dest = Join-Path $env:LOCALAPPDATA "Programs\FroggyFin"
$startLnk = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\FroggyFin.lnk"
$oldStartLnk = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\FrogFin.lnk"
$deskLnk = Join-Path ([Environment]::GetFolderPath("Desktop")) "FroggyFin.lnk"
$oldDeskLnk = Join-Path ([Environment]::GetFolderPath("Desktop")) "FrogFin.lnk"
Remove-Item $startLnk -Force
Remove-Item $deskLnk -Force
Remove-Item $oldStartLnk -Force
Remove-Item $oldDeskLnk -Force
Remove-Item "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\FroggyFin" -Recurse -Force
# Clean up any leftovers from the old Tazzfin name
Remove-Item (Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\Tazzfin.lnk") -Force
Remove-Item (Join-Path ([Environment]::GetFolderPath("Desktop")) "Tazzfin.lnk") -Force
Remove-Item "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Tazzfin" -Recurse -Force
Remove-Item (Join-Path $env:LOCALAPPDATA "Programs\Tazzfin") -Recurse -Force
Start-Sleep -Milliseconds 500
Remove-Item (Join-Path $env:LOCALAPPDATA "FroggyFin") -Recurse -Force
Remove-Item (Join-Path $env:LOCALAPPDATA "Tazzfin") -Recurse -Force
Remove-Item $dest -Recurse -Force
Write-Host "FroggyFin uninstalled. Local credentials and caches were removed."
