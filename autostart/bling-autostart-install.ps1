# Register logon autostart for DayShell Bling Pointer. DO NOT RUN until user approves the look.
# Usage: powershell -ExecutionPolicy Bypass -File bling-autostart-install.ps1 [-StartNow]
param([switch]$StartNow)
$TaskName = "DayShellBlingPointer"
$Launcher = (Join-Path $PSScriptRoot "bling-launch.ps1")
if (-not (Test-Path $Launcher)) { Write-Output '{"ok":false,"error":"launcher missing"}'; exit 1 }
$action = New-ScheduledTaskAction -Execute "powershell.exe" -Argument ("-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File `"" + $Launcher + "`"")
$trigger = New-ScheduledTaskTrigger -AtLogOn -User $env:USERNAME
$trigger.Delay = "PT10S"
$principal = New-ScheduledTaskPrincipal -UserId $env:USERNAME -LogonType Interactive -RunLevel Limited
$settings = New-ScheduledTaskSettingsSet -MultipleInstances IgnoreNew -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1) -ExecutionTimeLimit (New-TimeSpan -Seconds 0) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Description "DayShell Bling Pointer overlay autostart (guarded launcher)" -Force | Out-Null
Write-Output ('{"ok":true,"task":"' + $TaskName + '","trigger":"AtLogOn+10s","started_now":' + $StartNow.IsPresent.ToString().ToLower() + '}')
if ($StartNow) { Start-ScheduledTask -TaskName $TaskName }
