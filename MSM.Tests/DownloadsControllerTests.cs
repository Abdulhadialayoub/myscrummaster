using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using MSM.BL.Options;
using MSM.UI.Controllers;
using Xunit;

namespace MSM.Tests;

public class DownloadsControllerTests
{
    [Fact]
    public void GetInstallScript_ReturnsPowerShellInstallerWithOriginAndLocalAppData()
    {
        var controller = CreateController(Path.GetTempPath());

        var result = controller.GetInstallScript();

        var content = Assert.IsType<ContentResult>(result);
        Assert.Equal("text/plain; charset=utf-8", content.ContentType);
        Assert.NotNull(content.Content);
        Assert.Contains("https://msm.example.com/downloads/msm-win-x64.exe", content.Content);
        Assert.Contains("LOCALAPPDATA", content.Content);
        Assert.Contains("MyScrumMaster Tray.lnk", content.Content);
        Assert.Contains("@{ serverUrl = 'https://msm.example.com' }", content.Content);
    }

    [Fact]
    public void GetInfo_DetectsPackagedBinariesInConfiguredPath()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"msm-dl-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var cliPath = Path.Combine(tempDir, "msm.exe");
            File.WriteAllBytes(cliPath, [1, 2, 3, 4]);

            var controller = CreateController(tempDir);
            var result = controller.GetInfo();

            var ok = Assert.IsType<OkObjectResult>(result);
            var json = System.Text.Json.JsonSerializer.Serialize(ok.Value, System.Text.Json.JsonSerializerOptions.Web);
            Assert.Contains("\"cliAvailable\":true", json);
            Assert.Contains("\"cliSizeBytes\":4", json);
            Assert.Contains("\"cliSha256\":\"9f64a747e1b97f131fabb6b447296c9b6f0201e79fb3c5356e6c77e89b6a806a\"", json);
            Assert.Contains("\"trayAvailable\":false", json);
            Assert.Contains("https://msm.example.com/install.ps1", json);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    private static DownloadsController CreateController(string cliDownloadsPath)
    {
        var controller = new DownloadsController(
            new FakeWebHostEnvironment(),
            Options.Create(new MsmOptions { CliDownloadsPath = cliDownloadsPath }));

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Scheme = "https";
        httpContext.Request.Host = new HostString("msm.example.com");

        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        return controller;
    }

    private sealed class FakeWebHostEnvironment : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = string.Empty;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "MSM.UI";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public string EnvironmentName { get; set; } = "Production";
    }
}
