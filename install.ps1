# Installs Dorost for the current user. Run again to update.  -Uninstall removes it.
param([switch]$Uninstall)
$to = Join-Path $env:LOCALAPPDATA 'Programs\Dorost'; $exe = Join-Path $to 'Dorost.exe'
$link = Join-Path ([Environment]::GetFolderPath('Programs')) 'Dorost.lnk'
Get-Process Dorost -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | Stop-Process -Force
Start-Sleep -Milliseconds 400
if ($Uninstall) {
    if (Test-Path $exe) { Start-Process $exe '--unregister' -Wait }
    Remove-Item $to -Recurse -Force -ErrorAction SilentlyContinue; Remove-Item $link -ErrorAction SilentlyContinue
    'Dorost removed.'; return
}
New-Item -ItemType Directory -Force $to | Out-Null
Copy-Item (Join-Path $PSScriptRoot 'app\*') $to -Recurse -Force
$s = (New-Object -ComObject WScript.Shell).CreateShortcut($link); $s.TargetPath = $exe; $s.WorkingDirectory = $to; $s.Save()
Start-Process $exe
"Dorost installed in $to"
