param(
    [string]$Url = "http://localhost:5095",
    [switch]$NoBrowser,
    [switch]$StopIfStarted
)

$ErrorActionPreference = "Stop"
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$Root = Split-Path -Parent $ScriptDir
$LogDir = Join-Path $Root "logs"
$LogFile = Join-Path $LogDir "daily-9am-scheduler.log"

New-Item -ItemType Directory -Force -Path $LogDir | Out-Null

function Write-Log {
    param([string]$Message)
    $ts = (Get-Date).ToString("yyyy-MM-dd HH:mm:ss")
    Add-Content -Path $LogFile -Value "[$ts] $Message"
    Write-Host "[$ts] $Message"
}

function Test-LeadPilotHealth {
    try {
        $h = Invoke-RestMethod -Uri "$Url/api/health" -TimeoutSec 2
        return ($h.status -eq "Healthy" -and $h.app -eq "LeadPilot")
    } catch {
        return $false
    }
}

$StartedByScript = $null

try {
    Write-Log "LeadPilot Daily 9AM Runner started (root: $Root)."

    # 1. Ensure React frontend build exists so dashboard loads immediately
    $WwwRootIndex = Join-Path $Root "src\LeadPilot.Api\wwwroot\index.html"
    if (-not (Test-Path $WwwRootIndex)) {
        Write-Log "Frontend bundle missing; building frontend..."
        npm --prefix (Join-Path $Root "frontend") run build | Out-Null
    }

    # 2. Start LeadPilot API if it is not already running
    if (-not (Test-LeadPilotHealth)) {
        $ProjectPath = Join-Path $Root "src\LeadPilot.Api\LeadPilot.Api.csproj"
        $DllDebug = Join-Path $Root "src\LeadPilot.Api\bin\Debug\net8.0\LeadPilot.Api.dll"
        $DllRelease = Join-Path $Root "src\LeadPilot.Api\bin\Release\net8.0\LeadPilot.Api.dll"

        if (Test-Path $DllRelease) {
            Write-Log "Starting LeadPilot API (Release DLL) at $Url ..."
            $StartedByScript = Start-Process -FilePath "dotnet" `
                -ArgumentList "`"$DllRelease`" --urls $Url" `
                -WorkingDirectory (Join-Path $Root "src\LeadPilot.Api") `
                -WindowStyle Hidden -PassThru
        } elseif (Test-Path $DllDebug) {
            Write-Log "Starting LeadPilot API (Debug DLL) at $Url ..."
            $StartedByScript = Start-Process -FilePath "dotnet" `
                -ArgumentList "`"$DllDebug`" --urls $Url" `
                -WorkingDirectory (Join-Path $Root "src\LeadPilot.Api") `
                -WindowStyle Hidden -PassThru
        } else {
            Write-Log "Starting LeadPilot API via dotnet run at $Url ..."
            $StartedByScript = Start-Process -FilePath "dotnet" `
                -ArgumentList "run --project `"$ProjectPath`" --urls $Url" `
                -WorkingDirectory $Root `
                -WindowStyle Hidden -PassThru
        }

        $Ready = $false
        for ($i = 0; $i -lt 40; $i++) {
            Start-Sleep -Milliseconds 500
            if (Test-LeadPilotHealth) {
                $Ready = $true
                break
            }
        }

        if (-not $Ready) {
            throw "LeadPilot API did not become healthy at $Url within 20 seconds."
        }
        Write-Log "LeadPilot API is healthy and ready."
    } else {
        Write-Log "LeadPilot API is already running at $Url."
    }

    # 3. Trigger the compliant LinkedIn-only discovery run (processes queue, logs run, never invents leads)
    $RunResult = Invoke-RestMethod -Method Post -Uri "$Url/api/discovery/run" -TimeoutSec 60
    Write-Log "Discovery Run [$($RunResult.status)]: $($RunResult.summary)"

    # 4. Open LeadPilot dashboard window for morning review (human-in-the-loop)
    if (-not $NoBrowser) {
        $edge = "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
        $chrome = "C:\Program Files\Google\Chrome\Application\chrome.exe"
        if (Test-Path $edge) {
            Start-Process $edge "--app=$Url"
        } elseif (Test-Path $chrome) {
            Start-Process $chrome "--app=$Url"
        } else {
            Start-Process $Url
        }
        Write-Log "Opened LeadPilot dashboard at $Url."
    }

    Write-Log "LeadPilot Daily 9AM Runner completed successfully."
} catch {
    Write-Log "ERROR: $($_.Exception.Message)"
    exit 1
} finally {
    if ($StopIfStarted -and $StartedByScript -and -not $StartedByScript.HasExited) {
        Stop-Process -Id $StartedByScript.Id -Force
        Write-Log "Stopped temporary API process (PID $($StartedByScript.Id))."
    }
}
