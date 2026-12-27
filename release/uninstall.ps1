$ErrorActionPreference = "SilentlyContinue"
$dest = Join-Path $env:LOCALAPPDATA "Programs\FrogFin"
$startLnk = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\FrogFin.lnk"
$deskLnk = Join-Path ([Environment]::GetFolderPath("Desktop")) "FrogFin.lnk"
Remove-Item $startLnk -Force
Remove-Item $deskLnk -Force
Remove-Item "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\FrogFin" -Recurse -Force
# Clean up any leftovers from the old Tazzfin name
Remove-Item (Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\Tazzfin.lnk") -Force
Remove-Item (Join-Path ([Environment]::GetFolderPath("Desktop")) "Tazzfin.lnk") -Force
Remove-Item "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Tazzfin" -Recurse -Force
Remove-Item (Join-Path $env:LOCALAPPDATA "Programs\Tazzfin") -Recurse -Force
Start-Sleep -Milliseconds 500
Remove-Item (Join-Path $env:LOCALAPPDATA "FrogFin") -Recurse -Force
Remove-Item (Join-Path $env:LOCALAPPDATA "Tazzfin") -Recurse -Force
Remove-Item $dest -Recurse -Force
Write-Host "FrogFin uninstalled. Local credentials and caches were removed."
