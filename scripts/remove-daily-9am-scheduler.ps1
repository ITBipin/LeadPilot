param(
    [string]$TaskName = "LeadPilot Daily 9AM Runner"
)

$ErrorActionPreference = "Stop"
$Existing = Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue
if ($Existing) {
    Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false
    Write-Host "Removed Windows Scheduled Task: $TaskName" -ForegroundColor Yellow
} else {
    Write-Host "No scheduled task found with name: $TaskName" -ForegroundColor Gray
}
