using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using MSM.BL.Options;
using MSM.COMMON.Dtos;

namespace MSM.UI.Controllers;

[ApiController]
[AllowAnonymous]
[EnableRateLimiting("msm-api")]
public class DownloadsController(
    IWebHostEnvironment environment,
    IOptions<MsmOptions> options) : ControllerBase
{
    private static readonly ConcurrentDictionary<(string Path, long Length, DateTime WrittenAtUtc), string> Checksums = new();
    private readonly MsmOptions _options = options.Value;

    [HttpGet("/api/downloads/info")]
    [EndpointSummary("Check which programs can be downloaded")]
    public IActionResult GetInfo()
    {
        var origin = $"{Request.Scheme}://{Request.Host}";
        var cliPath = ResolveArtifactPath("msm-cli", "msm.exe");
        var trayPath = ResolveArtifactPath("msm-tray", "msm-tray.exe");

        var cliInfo = cliPath is not null ? new FileInfo(cliPath) : null;
        var trayInfo = trayPath is not null ? new FileInfo(trayPath) : null;

        return Ok(new DownloadInfoDto(
            cliInfo is not null, cliInfo?.Length ?? 0, GetSha256(cliInfo),
            trayInfo is not null, trayInfo?.Length ?? 0, GetSha256(trayInfo),
            $"{origin}/install.ps1",
            $"{origin}/downloads/msm-win-x64.exe",
            $"{origin}/downloads/msm-tray-win-x64.exe"));
    }

    /// <summary>Read once per file, because the programs are large and every tray app asks for this.</summary>
    private static string? GetSha256(FileInfo? file)
        => file is null ? null : Checksums.GetOrAdd((file.FullName, file.Length, file.LastWriteTimeUtc), static key =>
        {
            using var stream = System.IO.File.OpenRead(key.Path);
            return Convert.ToHexStringLower(SHA256.HashData(stream));
        });

    [HttpGet("/downloads/msm-win-x64.exe")]
    [EndpointSummary("Download msm.exe")]
    public IActionResult DownloadCliWindows()
    {
        var path = ResolveArtifactPath("msm-cli", "msm.exe");
        if (path is null)
        {
            return NotFound(new
            {
                error = "msm.exe binary is not packaged yet. Run 'dotnet publish MSM.CLI -c Release -r win-x64 --self-contained -o artifacts/msm-cli'."
            });
        }

        return PhysicalFile(path, "application/octet-stream", "msm.exe");
    }

    [HttpGet("/downloads/msm-tray-win-x64.exe")]
    [EndpointSummary("Download msm-tray.exe")]
    public IActionResult DownloadTrayWindows()
    {
        var path = ResolveArtifactPath("msm-tray", "msm-tray.exe");
        if (path is null)
        {
            return NotFound(new
            {
                error = "msm-tray.exe binary is not packaged yet. Run 'dotnet publish MSM.TRAY -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o artifacts/msm-tray'."
            });
        }

        return PhysicalFile(path, "application/octet-stream", "msm-tray.exe");
    }

    [HttpGet("/install.ps1")]
    [EndpointSummary("Get the PowerShell install script")]
    [Produces("text/plain")]
    public IActionResult GetInstallScript()
    {
        var origin = ResolveSafePublicOrigin();
        var script = $$"""
$ErrorActionPreference = 'Stop'
$InstallDir = Join-Path $env:LOCALAPPDATA 'MSM\bin'
New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null

$CliTarget = Join-Path $InstallDir 'msm.exe'
$TrayTarget = Join-Path $InstallDir 'msm-tray.exe'

Write-Host '[MSM] Downloading msm.exe...' -ForegroundColor Cyan
Invoke-WebRequest -Uri '{{origin}}/downloads/msm-win-x64.exe' -OutFile $CliTarget -UseBasicParsing

try {
    Invoke-WebRequest -Uri '{{origin}}/downloads/msm-tray-win-x64.exe' -OutFile $TrayTarget -UseBasicParsing -ErrorAction Stop
    Write-Host '[MSM] Downloaded msm-tray.exe (Windows System Tray)' -ForegroundColor Cyan
} catch {
    Write-Host '[MSM] msm-tray.exe was not installed or updated. If it is running, exit it and run this again.' -ForegroundColor Yellow
}

if (Test-Path $TrayTarget) {
    $Shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'MyScrumMaster Tray.lnk'))
    $Shortcut.TargetPath = $TrayTarget
    $Shortcut.Save()
}

$UserPath = [Environment]::GetEnvironmentVariable('Path', 'User')
$Segments = @()
if ($UserPath) { $Segments = $UserPath -split ';' | Where-Object { $_ -ne '' } }
if ($Segments -notcontains $InstallDir) {
    $NewPath = (($Segments + $InstallDir) -join ';')
    [Environment]::SetEnvironmentVariable('Path', $NewPath, 'User')
}
if (($env:Path -split ';') -notcontains $InstallDir) {
    $env:Path = "$env:Path;$InstallDir"
}

# Tells msm and msm-tray which server to use. An existing sign-in is never replaced.
$ConfigPath = Join-Path ([Environment]::GetFolderPath('UserProfile')) '.msm\config.json'
if (-not (Test-Path $ConfigPath)) {
    New-Item -ItemType Directory -Force -Path (Split-Path $ConfigPath) | Out-Null
    @{ serverUrl = '{{origin}}' } | ConvertTo-Json | Set-Content -Path $ConfigPath -Encoding UTF8
}

Write-Host "[MSM] Installed to $InstallDir" -ForegroundColor Green
Write-Host ''
Write-Host 'Next step:' -ForegroundColor White
Write-Host '  msm setup --ide all --repo C:\path\to\your-repo --server {{origin}}'
Write-Host '  It signs you in with your browser, creates the project if it is new, and connects your AI tools.'
Write-Host '  Or open MyScrumMaster Tray from the Start menu to sign in, watch repositories and connect AI tools without commands.'
""";

        return Content(script, "text/plain; charset=utf-8");
    }

    private string ResolveSafePublicOrigin()
    {
        var configured = !string.IsNullOrWhiteSpace(_options.PublicUrl)
            ? _options.PublicUrl
            : _options.AllowedOrigins.FirstOrDefault(o => !string.IsNullOrWhiteSpace(o));

        if (!string.IsNullOrWhiteSpace(configured)
            && Uri.TryCreate(configured.Trim(), UriKind.Absolute, out var configuredUri)
            && (configuredUri.Scheme == Uri.UriSchemeHttp || configuredUri.Scheme == Uri.UriSchemeHttps))
        {
            return configuredUri.GetLeftPart(UriPartial.Authority);
        }

        var candidate = $"{Request.Scheme}://{Request.Host}";
        if (Uri.TryCreate(candidate, UriKind.Absolute, out var requestUri)
            && (requestUri.Scheme == Uri.UriSchemeHttp || requestUri.Scheme == Uri.UriSchemeHttps)
            && !candidate.AsSpan().ContainsAny("'\"`$; \r\n\t"))
        {
            return requestUri.GetLeftPart(UriPartial.Authority);
        }

        return "http://localhost:8080";
    }

    private string? ResolveArtifactPath(string artifactFolder, string fileName)
    {
        if (!string.IsNullOrWhiteSpace(_options.CliDownloadsPath))
        {
            var configured = Path.Combine(_options.CliDownloadsPath, fileName);
            if (System.IO.File.Exists(configured))
                return Path.GetFullPath(configured);
        }

        var localDownloads = Path.Combine(environment.ContentRootPath, "downloads", fileName);
        if (System.IO.File.Exists(localDownloads))
            return Path.GetFullPath(localDownloads);

        var repoArtifacts = Path.GetFullPath(
            Path.Combine(environment.ContentRootPath, "..", "artifacts", artifactFolder, fileName));
        if (System.IO.File.Exists(repoArtifacts))
            return repoArtifacts;

        return null;
    }
}
