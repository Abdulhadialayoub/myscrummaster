using System.Text.Json.Nodes;
using MSM.CLI.Init;
using Xunit;

namespace MSM.Tests;

public class AgentSetupTests
{
    [Fact]
    public void BuildContent_KeepsOtherSettings_AndIsRepeatable()
    {
        const string existing = """{"theme":"dark","mcpServers":{"other":{"command":"x","env":{"KEY":"v"}}}}""";

        var merged = McpConfigFile.BuildContent("claude", existing, "C:\\repo", "C:\\bin\\msm.exe");

        var root = JsonNode.Parse(merged)!;
        Assert.Equal("dark", (string?)root["theme"]);
        Assert.Equal("v", (string?)root["mcpServers"]!["other"]!["env"]!["KEY"]);
        Assert.Equal("C:/bin/msm.exe", (string?)root["mcpServers"]!["msm"]!["command"]);
        Assert.Equal(merged, McpConfigFile.BuildContent("claude", merged, "C:\\repo", "C:\\bin\\msm.exe"));
    }

    [Fact]
    public void BuildContent_WritesOpenCodeAndCodexFormats()
    {
        var openCode = JsonNode.Parse(McpConfigFile.BuildContent("opencode", null, "/repo", "msm"))!["mcp"]!["servers"]!["msm"]!;
        Assert.Equal("local", (string?)openCode["type"]);
        Assert.Equal(["msm", "mcp-serve", "--repo", "/repo"], openCode["command"]!.AsArray().Select(n => (string)n!));

        var toml = McpConfigFile.BuildContent("codex", "model = \"x\"\n\n[mcp_servers.other]\ncommand = \"y\"\n", "/repo", "msm");
        Assert.StartsWith("model = \"x\"", toml);
        Assert.Contains("[mcp_servers.msm]\ncommand = \"msm\"\nargs = [\"mcp-serve\", \"--repo\", \"/repo\"]", toml);
        Assert.Equal(toml, McpConfigFile.BuildContent("codex", toml, "/repo", "msm"));
    }

    [Theory]
    [InlineData("claude", "{ // keep this comment\n \"mcpServers\": {} }")]
    [InlineData("claude", """{"mcpServers":[]}""")]
    [InlineData("codex", "[mcp_servers.msm]\ncommand = \"custom\"\n")]
    public void BuildContent_RefusesFilesItCannotEditSafely(string ide, string existing)
        => Assert.Throws<FormatException>(() => McpConfigFile.BuildContent(ide, existing, "/repo", "msm"));

    [Fact]
    public void MergeBlock_KeepsDeveloperText_AndReplacesOnlyTheManagedBlock()
    {
        var first = AgentRulesGenerator.MergeBlock("# Our rules\r\nUse tabs.\r\n");
        Assert.StartsWith("# Our rules\r\nUse tabs.\r\n", first);
        Assert.Contains("msm_start_task", first);
        Assert.Equal(first, AgentRulesGenerator.MergeBlock(first));

        var outdated = first.Replace("msm_start_task", "old_tool") + "After\r\n";
        var refreshed = AgentRulesGenerator.MergeBlock(outdated);
        Assert.Equal(first + "After\r\n", refreshed);
    }
}
