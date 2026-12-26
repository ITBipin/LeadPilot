param(
    [switch]$RebuildFrontend
)

$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $Root

$WwwRootIndex = Join-Path $Root "src\LeadPilot.Api\wwwroot\index.html"
if ($RebuildFrontend -or -not (Test-Path $WwwRootIndex)) {
    Write-Host "Building React dashboard into src\LeadPilot.Api\wwwroot..." -ForegroundColor Cyan
    if (-not (Test-Path (Join-Path $Root "frontend\node_modules"))) {
        npm --prefix frontend install
    }
    npm --prefix frontend run build
}

$Url = "http://localhost:5095"
Write-Host "Starting LeadPilot (LinkedIn-Only Client Acquisition Agent) at $Url ..." -ForegroundColor Green
Write-Host "Press Ctrl+C to stop." -ForegroundColor Gray

# Open standalone app window (falls back to default browser) once server starts
Start-Job -ScriptBlock {
    param($TargetUrl)
    Start-Sleep -Seconds 3
    $edge = "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
    $chrome = "C:\Program Files\Google\Chrome\Application\chrome.exe"
    if (Test-Path $edge) {
        Start-Process $edge "--app=$TargetUrl"
    } elseif (Test-Path $chrome) {
        Start-Process $chrome "--app=$TargetUrl"
    } else {
        Start-Process $TargetUrl
    }
} -ArgumentList $Url | Out-Null

dotnet run --project "src\LeadPilot.Api\LeadPilot.Api.csproj" --urls $Url
