param(
    [string]$TaskName = "LeadPilot Daily 9AM Runner",
    [string]$RunTime = "09:00",
    [switch]$NoBrowser
)

$ErrorActionPreference = "Stop"
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$RunnerScript = Join-Path $ScriptDir "run-daily-9am-task.ps1"

if (-not (Test-Path $RunnerScript)) {
    throw "Runner script not found: $RunnerScript"
}

$Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$RunnerScript`""
if ($NoBrowser) {
    $Arguments += " -NoBrowser"
}

$Action = New-ScheduledTaskAction -Execute "powershell.exe" -Argument $Arguments
$Trigger = New-ScheduledTaskTrigger -Daily -At $RunTime
$Settings = New-ScheduledTaskSettingsSet `
    -StartWhenAvailable `
    -AllowStartIfOnBatteries `
    -DontStopIfGoingOnBatteries `
    -ExecutionTimeLimit (New-TimeSpan -Minutes 15) `
    -MultipleInstances IgnoreNew

Register-ScheduledTask `
    -TaskName $TaskName `
    -Action $Action `
    -Trigger $Trigger `
    -Settings $Settings `
    -Description "Runs LeadPilot daily at $RunTime IST to execute the compliant LinkedIn-only discovery queue and open the review dashboard." `
    -Force | Out-Null

$Task = Get-ScheduledTask -TaskName $TaskName
$Info = Get-ScheduledTaskInfo -TaskName $TaskName

Write-Host "Registered Windows Scheduled Task successfully!" -ForegroundColor Green
Write-Host "  Task Name : $($Task.TaskName)"
Write-Host "  State     : $($Task.State)"
Write-Host "  Daily Time: $RunTime (local machine time / IST)"
Write-Host "  Next Run  : $($Info.NextRunTime)"
Write-Host "  Runner    : $RunnerScript"
