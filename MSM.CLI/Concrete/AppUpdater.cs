using System.Net.Http.Json;
using System.Security.Cryptography;
using MSM.COMMON.Dtos;

namespace MSM.CLI.Concrete;

/// <summary>Keeps msm-tray.exe, and msm.exe beside it, the same as the ones the server offers.</summary>
public sealed class AppUpdater(HttpClient http, string folder)
{
    private const string TrayName = "msm-tray.exe";
    private const string CliName = "msm.exe";

    /// <summary>A program on this computer that differs from the server's.</summary>
    public sealed record OutdatedApp(string Path, Uri DownloadUrl, string Sha256, long SizeBytes);

    /// <summary>Without HTTPS, someone on the network could send another program in place of the update.</summary>
    public static bool IsAllowed(string serverUrl)
        => Uri.TryCreate(serverUrl, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.IsLoopback);

    /// <summary>Empty when everything is current, or when the server offers no programs.</summary>
    /// <param name="addCli">Also returns msm.exe when it is not on this computer yet.</param>
    public async Task<List<OutdatedApp>> FindAsync(string serverUrl, bool addCli = false, CancellationToken cancellationToken = default)
    {
        var server = new Uri(serverUrl.TrimEnd('/') + "/");
        // A program built from source has its .dll next to it and is not replaced.
        if (!IsAllowed(serverUrl) || File.Exists(Path.Combine(folder, "msm-tray.dll")))
            return [];

        var info = await http.GetFromJsonAsync<DownloadInfoDto>(new Uri(server, "api/downloads/info"), cancellationToken);
        var outdated = new List<OutdatedApp>();
        foreach (var (name, sha256, size, url) in new[]
                 {
                     (CliName, info?.CliSha256, info?.CliSizeBytes, "downloads/msm-win-x64.exe"),
                     (TrayName, info?.TraySha256, info?.TraySizeBytes, "downloads/msm-tray-win-x64.exe")
                 })
        {
            var path = Path.Combine(folder, name);
            if (string.IsNullOrEmpty(sha256))
                continue;
            if (File.Exists(path) ? !await HasSha256Async(path, sha256, cancellationToken) : addCli && name == CliName)
                outdated.Add(new OutdatedApp(path, new Uri(server, url), sha256, size ?? 0));
        }
        return outdated;
    }

    /// <summary>Downloads and checks every program first, so a failed or stopped download changes nothing.</summary>
    /// <param name="progress">Receives the downloaded part of all programs, from 0 to 1.</param>
    public async Task InstallAsync(IReadOnlyCollection<OutdatedApp> apps, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        var total = Math.Max(1, apps.Sum(a => a.SizeBytes));
        var received = 0L;
        try
        {
            foreach (var app in apps)
            {
                using var response = await http.GetAsync(app.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                response.EnsureSuccessStatusCode();
                await using (var download = await response.Content.ReadAsStreamAsync(cancellationToken))
                await using (var file = File.Create(NewPath(app.Path)))
                {
                    var buffer = new byte[256 * 1024];
                    int count;
                    while ((count = await download.ReadAsync(buffer, cancellationToken)) > 0)
                    {
                        await file.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
                        received += count;
                        progress?.Report(Math.Min(1, (double)received / total));
                    }
                }
                if (!await HasSha256Async(NewPath(app.Path), app.Sha256, cancellationToken))
                    throw new InvalidDataException($"The downloaded {Path.GetFileName(app.Path)} is damaged.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            foreach (var app in apps)
            {
                if (!File.Exists(app.Path))
                {
                    File.Move(NewPath(app.Path), app.Path);
                    continue;
                }

                // Windows does not let a running program be overwritten, but it can be renamed.
                var old = $"{app.Path}.{Guid.NewGuid():N}.old";
                File.Move(app.Path, old);
                try
                {
                    File.Move(NewPath(app.Path), app.Path);
                }
                catch
                {
                    File.Move(old, app.Path);
                    throw;
                }
            }
        }
        finally
        {
            foreach (var app in apps)
                TryDelete(NewPath(app.Path));
        }
    }

    /// <summary>Removes replaced programs and downloads that were cut off. A program that still runs, such as msm.exe in an AI tool, is removed next time.</summary>
    /// <returns>True on the first start of a new tray app.</returns>
    public static bool DeleteReplaced(string folder)
    {
        var trayReplaced = false;
        foreach (var name in new[] { CliName, TrayName })
        {
            TryDelete(NewPath(Path.Combine(folder, name)));
            foreach (var old in Directory.EnumerateFiles(folder, $"{name}.*.old"))
                trayReplaced |= TryDelete(old) && name == TrayName;
        }
        return trayReplaced;
    }

    // Beside the program and not in the temp folder: a move on the same disk cannot stop halfway.
    private static string NewPath(string path) => path + ".new";

    private static async Task<bool> HasSha256Async(string path, string sha256, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        return Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken)).Equals(sha256, StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryDelete(string path)
    {
        try
        {
            File.Delete(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
