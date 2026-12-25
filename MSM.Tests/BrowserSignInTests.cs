using System.Net;
using System.Web;
using MSM.CLI.Concrete;
using Xunit;

namespace MSM.Tests;

public class BrowserSignInTests
{
    private static async Task<(string? Token, HttpStatusCode Forged, FakeMsmApiClient Api)> RunAsync(string answer)
    {
        var api = new FakeMsmApiClient();
        var opened = new TaskCompletionSource<Uri>();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var signIn = BrowserSignIn.RunAsync(api, "https://msm.test/", "My PC", url => opened.SetResult(new Uri(url)), timeout.Token);

        var page = await opened.Task;
        var query = HttpUtility.ParseQueryString(page.Query);
        Assert.Equal("https://msm.test/connect", page.GetLeftPart(UriPartial.Path));
        Assert.Equal("My PC", query["device"]);

        using var browser = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{query["port"]}/") };
        var forged = await browser.GetAsync("callback?code=stolen&state=wrong");
        (await browser.GetAsync($"callback?{answer}&state={query["state"]}")).EnsureSuccessStatusCode();
        return (await signIn, forged.StatusCode, api);
    }

    [Fact]
    public async Task RunAsync_ReturnsToken_AndIgnoresAnswersWithAnotherState()
    {
        var (token, forged, api) = await RunAsync("code=abc");

        Assert.Equal(TestSecrets.Get("pat"), token);
        Assert.Equal(HttpStatusCode.NotFound, forged);
        Assert.Equal("abc", api.LastConnect?.Code);
    }

    [Fact]
    public async Task RunAsync_ReturnsNull_WhenTheUserCancels()
        => Assert.Null((await RunAsync("error=cancelled")).Token);

    [Fact]
    public async Task RunAsync_StillAnswersTheBrowser_WhenTheServerDoesNotConfirm()
    {
        // HttpClient reports its own timeout this way.
        var api = new FakeMsmApiClient { ConnectError = new TaskCanceledException() };
        var opened = new TaskCompletionSource<Uri>();
        var signIn = BrowserSignIn.RunAsync(api, "https://msm.test/", "My PC", url => opened.SetResult(new Uri(url)));
        var query = HttpUtility.ParseQueryString((await opened.Task).Query);

        using var browser = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        var page = await browser.GetStringAsync($"http://127.0.0.1:{query["port"]}/callback?code=abc&state={query["state"]}");

        Assert.Contains("Sign-in did not finish", page);
        await Assert.ThrowsAsync<TaskCanceledException>(() => signIn);
    }
}
