# Builds artifacts/iis.zip: API, website, msm.exe and msm-tray.exe for Windows (IIS) hosting such as MonsterASP.NET.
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

    Push-Location 'MSM.WEB'
    try {
        if (-not (Test-Path 'node_modules')) { Invoke-Step { npm.cmd ci } }
        Invoke-Step { npm.cmd run build }
    }
    finally { Pop-Location }

    $exe = '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true', '-p:PublishSingleFile=true', '--disable-build-servers'
    Invoke-Step { dotnet publish MSM.CLI/MSM.CLI.csproj @exe -o (Join-Path $artifacts 'msm-cli') }
    Invoke-Step { dotnet publish MSM.TRAY/MSM.TRAY.csproj @exe -o (Join-Path $artifacts 'msm-tray') }
    # Restores the shared projects without a runtime again, so normal builds keep working.
    Invoke-Step { dotnet restore MyScrumMaster.slnx --disable-build-servers }
    Invoke-Step { dotnet publish MSM.UI/MSM.UI.csproj -c Release --no-restore --disable-build-servers -o $site }

    Copy-Item 'MSM.WEB/dist' (Join-Path $site 'wwwroot') -Recurse
    $downloads = New-Item -ItemType Directory (Join-Path $site 'downloads')
    Copy-Item (Join-Path $artifacts 'msm-cli/msm.exe'), (Join-Path $artifacts 'msm-tray/msm-tray.exe') $downloads
    # Local-only settings must never reach a server.
    Remove-Item (Join-Path $site 'appsettings.Development.json') -ErrorAction SilentlyContinue

    Compress-Archive -Path (Join-Path $site '*') -DestinationPath $zip -Force
}
finally { Pop-Location }

Write-Host "Ready: $zip ($([math]::Round((Get-Item $zip).Length / 1MB)) MB). See DEPLOYMENT.md, section 8." -ForegroundColor Green
