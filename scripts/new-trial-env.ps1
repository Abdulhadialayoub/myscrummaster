# Creates .env.trial for docker-compose.prod.yml with random secrets. Never overwrites an existing file.
param(
    [Parameter(Mandatory)][uri]$PublicUrl
)

$ErrorActionPreference = 'Stop'
if (-not $PublicUrl.IsAbsoluteUri -or $PublicUrl.Scheme -notin 'http', 'https') {
    throw 'PublicUrl must be a full address, for example http://192.168.1.20:8080'
}

$path = Join-Path (Split-Path $PSScriptRoot -Parent) '.env.trial'
if (Test-Path $path) {
    throw "$path already exists. Edit it yourself, or move it away first. Changing its passwords locks you out of an existing database."
}

function New-Secret {
    $bytes = New-Object byte[] 36
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
    # Hex only, so the value is safe inside a connection string and in .env.
    -join ($bytes | ForEach-Object { $_.ToString('x2') })
}

# With HTTPS a reverse proxy on this computer forwards to port 8080; with HTTP the port itself is opened to the network.
$isHttps = $PublicUrl.Scheme -eq 'https'
$lines = @(
    "APP_PORT=$(if ($isHttps) { 8080 } else { $PublicUrl.Port })"
    "APP_BIND_HOST=$(if ($isHttps) { '127.0.0.1' } else { '0.0.0.0' })"
    "BRAIN_PUBLIC_URL=$($PublicUrl.GetLeftPart([UriPartial]::Authority))"
    'POSTGRES_DB=msm_brain'
    'POSTGRES_USER=msm'
    "POSTGRES_PASSWORD=$(New-Secret)"
    "BRAIN_JWT_SIGNING_KEY=$(New-Secret)"
    "BRAIN_WEBHOOK_SECRET=$(New-Secret)"
)
[IO.File]::WriteAllLines($path, $lines)
Write-Host "Created $path. Keep it private and backed up." -ForegroundColor Green
