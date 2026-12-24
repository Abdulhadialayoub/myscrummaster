using System.Text.Json;
using MSM.CLI.Config;
using Xunit;

namespace MSM.Tests;

public class CliConfigTests
{
    private static readonly string Root = Path.GetTempPath();
    private static readonly string WorkRepo = Path.Combine(Root, "work");
    private static readonly string HomeRepo = Path.Combine(Root, "home");

    private static CliConfig TwoServers()
    {
        var config = new CliConfig { ServerUrl = "https://work.test", PersonalAccessToken = "work", WatchedRepositories = [WorkRepo] };
        config.UseServer("https://home.test/");
        config.PersonalAccessToken = "home";
        config.WatchedRepositories.Add(HomeRepo);
        return config;
    }

    [Fact]
    public void UseServer_KeepsTokenAndRepositoriesPerServer()
    {
        var config = JsonSerializer.Deserialize<CliConfig>(JsonSerializer.Serialize(TwoServers()))!;
        Assert.Equal("https://home.test", config.ServerUrl);
        Assert.Equal([HomeRepo], config.WatchedRepositories);

        config.UseServer("HTTPS://WORK.test/");

        Assert.Equal("work", config.PersonalAccessToken);
        Assert.Equal([WorkRepo], config.WatchedRepositories);
        Assert.Equal("home", Assert.Single(config.OtherServers).PersonalAccessToken);
    }

    [Fact]
    public void UseServer_NeverSendsTheOldTokenToANewServer_AndDropsAnUnusedDefault()
    {
        var config = new CliConfig();
        config.UseServer("https://work.test");
        Assert.Empty(config.OtherServers);

        config.PersonalAccessToken = "work";
        config.UseServer("https://new.test");
        Assert.False(config.HasCredentials());
    }

    [Theory]
    [InlineData(7, null, true)]
    [InlineData(7, 6, false)]
    [InlineData(7, 7, true)]
    [InlineData(1, 1, true)]
    [InlineData(7, -5, true)]
    [InlineData(0, null, false)]
    [InlineData(0, 400, false)]
    public void UpdateCheck_FollowsTheChosenSchedule(int everyDays, int? daysSinceLast, bool isDue)
    {
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var config = new CliConfig { UpdateCheckDays = everyDays, LastUpdateCheckUtc = daysSinceLast is { } days ? now.AddDays(-days) : null };
        Assert.Equal(isDue, config.IsUpdateCheckDue(now));
    }

    [Fact]
    public void Secrets_AreEncryptedOnWindows_AndOldPlainFilesStillLoad()
    {
        var config = TwoServers();
        config.ApiKey = "shared-key";
        var json = JsonSerializer.Serialize(config);

        var loaded = JsonSerializer.Deserialize<CliConfig>(json)!;
        Assert.Equal("home", loaded.PersonalAccessToken);
        Assert.Equal("shared-key", loaded.ApiKey);
        Assert.Equal("work", Assert.Single(loaded.OtherServers).PersonalAccessToken);
        if (OperatingSystem.IsWindows())
        {
            Assert.DoesNotContain("shared-key", json);
            Assert.DoesNotContain("\"home\"", json);
            Assert.DoesNotContain("\"work\"", json);
        }

        Assert.Equal("old", JsonSerializer.Deserialize<CliConfig>("""{"PersonalAccessToken":"old"}""")!.PersonalAccessToken);
        Assert.Null(JsonSerializer.Deserialize<CliConfig>("""{"PersonalAccessToken":"dpapi:AAAA"}""")!.PersonalAccessToken);
    }

    [Theory]
    [InlineData("work/src", "https://work.test")]
    [InlineData("home", "https://home.test")]
    [InlineData("workshop", "https://home.test")]
    public void UseServerFor_PicksTheServerThatWatchesTheRepository(string path, string expected)
    {
        var config = TwoServers();
        config.UseServerFor(Path.Combine(Root, path));
        Assert.Equal(expected, config.ServerUrl);
    }

    [Fact]
    public void WatchRepository_MovesTheRepositoryToTheServerInUse()
    {
        var config = TwoServers();
        var work = Path.Combine(Root, "work");
        config.WatchRepository(work);
        config.WatchRepository(work);

        Assert.Single(config.WatchedRepositories, work);
        config.UseServerFor(work);
        Assert.Equal("https://home.test", config.ServerUrl);
    }

    [Fact]
    public void SignOut_KeepsOnlyTheAddressAndTheOtherServers()
    {
        var config = TwoServers();
        var server = config.ServerUrl;
        config.PersonalAccessToken = "token";
        config.DeveloperEmail = "ann@example.test";
        config.SignOut();

        Assert.Equal(server, config.ServerUrl);
        Assert.False(config.HasCredentials());
        Assert.Empty(config.DeveloperEmail);
        Assert.Empty(config.WatchedRepositories);
        Assert.Single(config.OtherServers);
    }
}
