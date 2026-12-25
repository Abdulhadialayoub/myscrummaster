using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using MSM.CLI.Concrete;
using MSM.COMMON.Dtos;
using Xunit;

namespace MSM.Tests;

public sealed class AppUpdaterTests : IDisposable
{
    private const string Server = "https://msm.example.com";
    private readonly string _folder = Directory.CreateTempSubdirectory("msm-update-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Update_ReplacesRunningPrograms_AndCleansUp()
    {
        Write("msm.exe", "old cli");
        Write("msm-tray.exe", "old tray");
        var updater = CreateUpdater("new tray");

        // Open like a running program: it can be renamed, but not overwritten.
        using (new FileStream(PathOf("msm-tray.exe"), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
        {
            var apps = await updater.FindAsync(Server);
            Assert.Equal(2, apps.Count);
            var parts = new PartList();
            await updater.InstallAsync(apps, parts);
            Assert.Equal(1, parts[^1]);
            Assert.Equal(parts.Order(), parts);
        }

        Assert.Equal("new cli", File.ReadAllText(PathOf("msm.exe")));
        Assert.Equal("new tray", File.ReadAllText(PathOf("msm-tray.exe")));
        Assert.Empty(await updater.FindAsync(Server));
        Write("msm-tray.exe.new", "cut off");
        Assert.True(AppUpdater.DeleteReplaced(_folder));
        Assert.False(AppUpdater.DeleteReplaced(_folder));
        Assert.Equal(2, Directory.GetFiles(_folder).Length);
    }

    [Fact]
    public async Task DamagedDownload_ChangesNothing()
    {
        Write("msm.exe", "old cli");
        Write("msm-tray.exe", "old tray");
        var updater = CreateUpdater("cut off");

        await Assert.ThrowsAsync<InvalidDataException>(async () => await updater.InstallAsync(await updater.FindAsync(Server)));

        Assert.Equal("old cli", File.ReadAllText(PathOf("msm.exe")));
        Assert.Equal("old tray", File.ReadAllText(PathOf("msm-tray.exe")));
        Assert.Equal(2, Directory.GetFiles(_folder).Length);
    }

    [Fact]
    public async Task Find_SkipsPlainHttp_MissingPrograms_AndBuildsFromSource()
    {
        Write("msm-tray.exe", "old tray");
        var updater = CreateUpdater("new tray");

        Assert.Empty(await updater.FindAsync("http://msm.example.com"));
        Assert.EndsWith("msm-tray.exe", Assert.Single(await updater.FindAsync(Server)).Path);
        await updater.InstallAsync((await updater.FindAsync(Server, addCli: true)).FindAll(a => a.Path.EndsWith("msm.exe")));
        Assert.Equal("new cli", File.ReadAllText(PathOf("msm.exe")));
        Write("msm-tray.dll", "");
        Assert.Empty(await updater.FindAsync(Server));
    }

    [Fact]
    public async Task StoppedDownload_ChangesNothing()
    {
        Write("msm-tray.exe", "old tray");
        var updater = CreateUpdater("new tray");
        using var stop = new CancellationTokenSource();
        var apps = await updater.FindAsync(Server);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => updater.InstallAsync(apps, new StopAtFirstPart(stop), stop.Token));

        Assert.Equal("old tray", File.ReadAllText(PathOf("msm-tray.exe")));
        Assert.Single(Directory.GetFiles(_folder));
    }

    private sealed class PartList : List<double>, IProgress<double>
    {
        public void Report(double value) => Add(value);
    }

    private sealed class StopAtFirstPart(CancellationTokenSource stop) : IProgress<double>
    {
        public void Report(double value) => stop.Cancel();
    }

    private string PathOf(string name) => Path.Combine(_folder, name);

    private void Write(string name, string text) => File.WriteAllText(PathOf(name), text);

    private AppUpdater CreateUpdater(string trayDownload)
        => new(new HttpClient(new FakeServer(trayDownload)), _folder);

    private sealed class FakeServer(string trayDownload) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = request.RequestUri!.AbsolutePath switch
                {
                    "/api/downloads/info" => JsonContent.Create(new DownloadInfoDto(true, 7, Hash("new cli"), true, 8, Hash("new tray"), "", "", "")),
                    "/downloads/msm-win-x64.exe" => new StringContent("new cli"),
                    _ => new StringContent(trayDownload)
                }
            });

        private static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}
