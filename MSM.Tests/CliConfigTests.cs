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
    [InlineData("work/src", "https://work.test")]
    [InlineData("home", "https://home.test")]
    [InlineData("workshop", "https://home.test")]
    public void UseServerFor_PicksTheServerThatWatchesTheRepository(string path, string expected)
    {
        var config = TwoServers();
        config.UseServerFor(Path.Combine(Root, path));
        Assert.Equal(expected, config.ServerUrl);
    }
}
