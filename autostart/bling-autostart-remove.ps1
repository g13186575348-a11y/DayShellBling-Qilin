# Remove bling autostart task. Add -Stop to also quit the running overlay.
param([switch]$Stop)
$TaskName = "DayShellBlingPointer"
if (Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue) {
  Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false
  Write-Output '{"ok":true,"task_removed":true}'
} else { Write-Output '{"ok":true,"task_removed":false,"note":"task was not registered"}' }
if ($Stop) { Get-Process -Name "DayShellBlingPointer" -ErrorAction SilentlyContinue | Stop-Process -Force }
