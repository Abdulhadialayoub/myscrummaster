using MSM.CLI.Git;
using MSM.CLI.Init;
using Xunit;

namespace MSM.Tests;

public sealed class RepositoryFinderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("msm-finder-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Find_ReturnsRepositories_AndSkipsNestedDeepAndPackageFolders()
    {
        var near = CreateFolder("near/.git");
        CreateFolder("near/inside/.git");
        CreateFolder("node_modules/package/.git");
        CreateFolder("a/b/c/deep/.git");
        var worktree = CreateFolder("a/worktree");
        File.WriteAllText(Path.Combine(worktree, ".git"), "gitdir: elsewhere");

        var found = RepositoryFinder.Find([(_root, 2), (Path.Combine(_root, "a"), 1)]);

        Assert.Equal([worktree, Path.GetDirectoryName(near)!], found.Order());
    }

    [Fact]
    public void AiTools_AreTheSupportedOnes_AndAreFoundInPath()
    {
        Assert.Equal(McpConfigFile.SupportedIdes.Order(), AiTool.All.Select(tool => tool.Ide).Order());

        var tool = new AiTool("x", "X", ["some-agent"], [Path.Combine(_root, "Vendor_*")]);
        Assert.False(tool.IsInstalled(_root));

        File.WriteAllText(Path.Combine(_root, "some-agent.cmd"), "");
        Assert.True(tool.IsInstalled(_root));
        Assert.False(tool.IsInstalled(""));

        CreateFolder("Vendor_123");
        Assert.True(tool.IsInstalled(""));
    }

    private string CreateFolder(string path) => Directory.CreateDirectory(Path.GetFullPath(Path.Combine(_root, path))).FullName;
}
