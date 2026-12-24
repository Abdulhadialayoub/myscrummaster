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
    public sealed record OutdatedApp(string Path, Uri DownloadUrl, string Sha256);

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
        foreach (var (name, sha256, url) in new[]
                 {
                     (CliName, info?.CliSha256, "downloads/msm-win-x64.exe"),
                     (TrayName, info?.TraySha256, "downloads/msm-tray-win-x64.exe")
                 })
        {
            var path = Path.Combine(folder, name);
            if (string.IsNullOrEmpty(sha256))
                continue;
            if (File.Exists(path) ? !await HasSha256Async(path, sha256, cancellationToken) : addCli && name == CliName)
                outdated.Add(new OutdatedApp(path, new Uri(server, url), sha256));
        }
        return outdated;
    }

    /// <summary>Downloads and checks every program first, so a failed download changes nothing.</summary>
    public async Task InstallAsync(IReadOnlyCollection<OutdatedApp> apps, CancellationToken cancellationToken = default)
    {
        try
        {
            foreach (var app in apps)
            {
                using var response = await http.GetAsync(app.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                response.EnsureSuccessStatusCode();
                await using (var file = File.Create(NewPath(app)))
                    await response.Content.CopyToAsync(file, cancellationToken);
                if (!await HasSha256Async(NewPath(app), app.Sha256, cancellationToken))
                    throw new InvalidDataException($"The downloaded {Path.GetFileName(app.Path)} is damaged.");
            }

            foreach (var app in apps)
            {
                if (!File.Exists(app.Path))
                {
                    File.Move(NewPath(app), app.Path);
                    continue;
                }

                // Windows does not let a running program be overwritten, but it can be renamed.
                var old = $"{app.Path}.{Guid.NewGuid():N}.old";
                File.Move(app.Path, old);
                try
                {
                    File.Move(NewPath(app), app.Path);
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
                TryDelete(NewPath(app));
        }
    }

    /// <summary>Removes replaced programs. One that still runs, such as msm.exe in an AI tool, is removed next time.</summary>
    public static void DeleteReplaced(string folder)
    {
        foreach (var name in new[] { CliName, TrayName })
        {
            foreach (var old in Directory.EnumerateFiles(folder, $"{name}.*.old"))
                TryDelete(old);
        }
    }

    private static string NewPath(OutdatedApp app) => app.Path + ".new";

    private static async Task<bool> HasSha256Async(string path, string sha256, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        return Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken)).Equals(sha256, StringComparison.OrdinalIgnoreCase);
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
