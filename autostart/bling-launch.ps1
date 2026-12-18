# DayShell Bling Pointer guarded launcher (prep only, 2026-12-17).
# The exe has no single-instance mutex yet, so this guard prevents double overlays.
# Edit the two settings below before enabling autostart.
$Color = "rainbow"        # rainbow|cyan|violet|pink|amber|green|mono|#RRGGBB
$HideSystemCursor = $false # $true adds --hide-system (blank OS cursor, restored on exit)

$Exe = (Join-Path (Split-Path $PSScriptRoot -Parent) "DayShellBlingPointer.exe")
if (-not (Test-Path $Exe)) { Write-Output '{"ok":false,"error":"exe missing"}'; exit 1 }
$running = Get-Process -Name "DayShellBlingPointer" -ErrorAction SilentlyContinue
if ($running) { Write-Output ("{`"ok`":true,`"already_running`":true,`"pid`":" + $running[0].Id + "}"); exit 0 }
$argsList = @("--color", $Color)
if ($HideSystemCursor) { $argsList += "--hide-system" }
$p = Start-Process -FilePath $Exe -ArgumentList $argsList -WorkingDirectory (Split-Path $Exe) -PassThru
Write-Output ("{`"ok`":true,`"started`":true,`"pid`":" + $p.Id + ",`"color`":`"" + $Color + "`"}")
