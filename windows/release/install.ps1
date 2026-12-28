$ErrorActionPreference = "Stop"
try {
  $here = Split-Path -Parent $MyInvocation.MyCommand.Path
  $dest = Join-Path $env:LOCALAPPDATA "Programs\FroggyFin"
  New-Item -ItemType Directory -Force -Path $dest | Out-Null
  Copy-Item (Join-Path $here "*") $dest -Recurse -Force
  $ws = New-Object -ComObject WScript.Shell
  $startDir = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs"
  $desk = [Environment]::GetFolderPath("Desktop")
  foreach ($dir in @($startDir, $desk)) {
    Remove-Item (Join-Path $dir "FrogFin.lnk") -Force -ErrorAction SilentlyContinue
    $lnk = $ws.CreateShortcut((Join-Path $dir "FroggyFin.lnk"))
    $lnk.TargetPath = Join-Path $dest "FroggyFin.exe"
    $lnk.WorkingDirectory = $dest
    $lnk.IconLocation = (Join-Path $dest "FroggyFin.exe") + ",0"
    $lnk.Save()
  }
  # Remove leftovers from the previous Tazzfin install (shortcuts, uninstall entry, program folder)
  Remove-Item (Join-Path $startDir "Tazzfin.lnk") -Force -ErrorAction SilentlyContinue
  Remove-Item (Join-Path $desk "Tazzfin.lnk") -Force -ErrorAction SilentlyContinue
  Remove-Item "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Tazzfin" -Recurse -Force -ErrorAction SilentlyContinue
  Remove-Item (Join-Path $env:LOCALAPPDATA "Programs\Tazzfin") -Recurse -Force -ErrorAction SilentlyContinue
  # Carry saved server/credentials over to the new data folder if still present
  $oldData = Join-Path $env:LOCALAPPDATA "Tazzfin"
  $newData = Join-Path $env:LOCALAPPDATA "FroggyFin"
  $oldData = Join-Path $env:LOCALAPPDATA "FrogFin"
  if ((Test-Path $oldData) -and (-not (Test-Path $newData))) { try { Move-Item $oldData $newData -Force } catch {} }
  if ((Test-Path $oldData) -and -not (Test-Path $newData)) {
    try { Move-Item $oldData $newData -Force -ErrorAction Stop } catch { }
  }
  $exe = Join-Path $dest "FroggyFin.exe"
  $ver = (Get-Item $exe).VersionInfo.FileVersion
  if (-not $ver) { $ver = "unknown" }
  $uninst = '"' + $exe + '" --uninstall'
  $size = [int]((Get-ChildItem $dest -Recurse -File | Measure-Object Length -Sum).Sum / 1KB)
  $reg = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\FroggyFin"
  New-Item -Path $reg -Force | Out-Null
  New-ItemProperty -Path $reg -Name DisplayName -Value "FroggyFin" -PropertyType String -Force | Out-Null
  New-ItemProperty -Path $reg -Name DisplayVersion -Value $ver -PropertyType String -Force | Out-Null
  New-ItemProperty -Path $reg -Name Publisher -Value "FroggyFin" -PropertyType String -Force | Out-Null
  New-ItemProperty -Path $reg -Name InstallLocation -Value $dest -PropertyType String -Force | Out-Null
  New-ItemProperty -Path $reg -Name DisplayIcon -Value ($exe + ",0") -PropertyType String -Force | Out-Null
  New-ItemProperty -Path $reg -Name UninstallString -Value ('"' + $uninst + '"') -PropertyType String -Force | Out-Null
  New-ItemProperty -Path $reg -Name QuietUninstallString -Value ('"' + $uninst + '"') -PropertyType String -Force | Out-Null
  New-ItemProperty -Path $reg -Name EstimatedSize -Value $size -PropertyType DWord -Force | Out-Null
  New-ItemProperty -Path $reg -Name NoModify -Value 1 -PropertyType DWord -Force | Out-Null
  New-ItemProperty -Path $reg -Name NoRepair -Value 1 -PropertyType DWord -Force | Out-Null
  New-ItemProperty -Path $reg -Name InstallDate -Value (Get-Date -Format "yyyyMMdd") -PropertyType String -Force | Out-Null
  New-ItemProperty -Path $reg -Name SystemComponent -Value 0 -PropertyType DWord -Force | Out-Null
  Write-Host "FroggyFin $ver installed to $dest"
  Write-Host "Uninstall from Settings > Apps > Installed apps > FroggyFin, or run: $uninst"
} catch {
  Write-Host "INSTALL FAILED:" $_.Exception.Message
  exit 1
}
