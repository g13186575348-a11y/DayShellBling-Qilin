# Status probe, JSON out. Safe to run anytime, changes nothing.
$exe = (Join-Path (Split-Path $PSScriptRoot -Parent) "DayShellBlingPointer.exe")
$proc = Get-Process -Name "DayShellBlingPointer" -ErrorAction SilentlyContinue
$task = Get-ScheduledTask -TaskName "DayShellBlingPointer" -ErrorAction SilentlyContinue
$o = [ordered]@{
  ok = $true
  exe_exists = (Test-Path $exe)
  exe_bytes = $(if (Test-Path $exe) { (Get-Item $exe).Length } else { 0 })
  running = [bool]$proc
  pid = $(if ($proc) { $proc[0].Id } else { $null })
  autostart_registered = [bool]$task
  autostart_state = $(if ($task) { "$($task.State)" } else { $null })
}
$o | ConvertTo-Json -Compress
