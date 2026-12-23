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

    $exe = '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true', '-p:PublishSingleFile=true', '--disable-build-servers'
    Invoke-Step { dotnet publish MSM.CLI/MSM.CLI.csproj @exe -o (Join-Path $artifacts 'msm-cli') }
    Invoke-Step { dotnet publish MSM.TRAY/MSM.TRAY.csproj @exe -o (Join-Path $artifacts 'msm-tray') }
    # Restores the shared projects without a runtime again, so normal builds keep working.
    Invoke-Step { dotnet restore MyScrumMaster.slnx --disable-build-servers }
    # Also builds the website and adds the two programs (see MSM.UI.csproj).
    Invoke-Step { dotnet publish MSM.UI/MSM.UI.csproj -c Release --no-restore --disable-build-servers -o $site }

    Compress-Archive -Path (Join-Path $site '*') -DestinationPath $zip -Force
}
finally { Pop-Location }

Write-Host "Ready: $zip ($([math]::Round((Get-Item $zip).Length / 1MB)) MB). See docs/deployment.md, section 8." -ForegroundColor Green
