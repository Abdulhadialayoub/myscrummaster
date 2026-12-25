using System.Net;
using MSM.CLI.Concrete;
using MSM.CLI.Config;
using MSM.CLI.Git;
using MSM.CLI.Watcher;
using Xunit;

namespace MSM.Tests;

public class RepoWatcherServiceTests
{
    [Fact]
    public async Task RunAsync_StopsReading_WhenTheServerRefusesTheToken()
    {
        var folder = Directory.CreateTempSubdirectory("msm-watch-").FullName;
        try
        {
            var config = new CliConfig { ServerUrl = "http://localhost", PersonalAccessToken = "msm_pat_removed" };
            using var http = new HttpClient(new RefusingHandler());
            using var log = new StringWriter();
            var watcher = new RepoWatcherService(folder, config, new FakeGitInspector(new RepoContext(folder, "repo", "main", [])), new MsmApiClient(http, config), log);

            await watcher.RunAsync().WaitAsync(TimeSpan.FromSeconds(10));

            Assert.Contains("you are signed out", log.ToString());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private sealed class RefusingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
    }
}
