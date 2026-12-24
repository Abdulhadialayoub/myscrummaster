# Builds artifacts/iis.zip: API, website, msm.exe and msm-tray.exe for Windows (IIS) hosting.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$artifacts = Join-Path $root 'artifacts'
$site = Join-Path $artifacts 'iis'
$zip = Join-Path $artifacts 'iis.zip'

function Invoke-Step([scriptblock]$Command) {
    & $Command
    if ($LASTEXITCODE -ne 0) { throw "Failed: $Command" }
}

Push-Location $root
try {
    if (Test-Path $site) { Remove-Item $site -Recurse -Force }

    Invoke-Step { dotnet restore MyScrumMaster.slnx --disable-build-servers }
    # Also builds the website and the two programs (see MSM.UI.csproj).
    Invoke-Step { dotnet publish MSM.UI/MSM.UI.csproj -c Release --no-restore --disable-build-servers -o $site }

    Compress-Archive -Path (Join-Path $site '*') -DestinationPath $zip -Force
}
finally { Pop-Location }

Write-Host "Ready: $zip ($([math]::Round((Get-Item $zip).Length / 1MB)) MB). See docs/deployment.md, section 8." -ForegroundColor Green
