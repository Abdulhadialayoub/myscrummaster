namespace MSM.CLI.Init;

/// <summary>An AI tool that MSM can connect, and the signs that it is installed on this computer.</summary>
/// <param name="Ide">The key in <see cref="McpConfigFile.SupportedIdes"/>.</param>
/// <param name="Commands">Programs that are looked up in PATH.</param>
/// <param name="Paths">Install locations. Variables are expanded, and the last part can hold a wildcard.</param>
public sealed record AiTool(string Ide, string Name, string[] Commands, string[] Paths)
{
    // Settings folders such as ~/.codex are no sign: they stay after an uninstall.
    public static IReadOnlyList<AiTool> All { get; } =
    [
        new("claude", "Claude Code", ["claude"],
            [@"%LOCALAPPDATA%\AnthropicClaude", @"%LOCALAPPDATA%\Packages\Claude_*", @"%USERPROFILE%\.local\bin\claude.exe", @"%USERPROFILE%\.vscode\extensions\anthropic.claude-code-*"]),
        new("cursor", "Cursor", ["cursor"],
            [@"%LOCALAPPDATA%\Programs\cursor", @"%ProgramFiles%\cursor"]),
        new("codex", "Codex", ["codex"],
            [@"%LOCALAPPDATA%\Packages\OpenAI.Codex_*", @"%USERPROFILE%\.vscode\extensions\openai.chatgpt-*"]),
        new("antigravity", "Antigravity", ["antigravity", "agy"],
            [@"%LOCALAPPDATA%\Programs\Antigravity", @"%LOCALAPPDATA%\agy"]),
        new("opencode", "OpenCode", ["opencode"], [])
    ];

    public bool IsInstalled() => IsInstalled(Environment.GetEnvironmentVariable("PATH") ?? string.Empty);

    public bool IsInstalled(string searchPath)
        => searchPath.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(folder => Commands.Any(command => new[] { "", ".exe", ".cmd" }.Any(end => File.Exists(Path.Combine(folder, command + end)))))
            || Paths.Any(path => Matches(Environment.ExpandEnvironmentVariables(path)));

    private static bool Matches(string path)
    {
        try
        {
            return Path.GetDirectoryName(path) is { } parent
                && Directory.Exists(parent)
                && Directory.EnumerateFileSystemEntries(parent, Path.GetFileName(path)).Any();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
