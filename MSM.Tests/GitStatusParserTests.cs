using MSM.CLI.Git;
using Xunit;

namespace MSM.Tests;

public class GitStatusParserTests
{
    [Fact]
    public void Parse_ExtractsBranchStagedUnstagedRenamedAndUntrackedFiles()
    {
        const string porcelainV2 = """
        # branch.oid 1234567890abcdef
        # branch.head feature/auth
        1 M. N... 100644 100644 100644 abc def Services/AuthService.cs
        1 .M N... 100644 100644 100644 abc def Controllers/AuthController.cs
        2 R. N... 100644 100644 100644 abc def R100 Models/UserAccount.cs	Models/User.cs
        ? README_DRAFT.md
        """;

        var snapshot = GitStatusParser.Parse(porcelainV2, DateTime.UtcNow);

        Assert.Equal("feature/auth", snapshot.Branch);
        Assert.Equal(4, snapshot.ModifiedFiles.Count);

        var staged = snapshot.ModifiedFiles[0];
        Assert.Equal("Services/AuthService.cs", staged.RelativePath);
        Assert.True(staged.IsStaged);
        Assert.Equal("modified", staged.ChangeType);

        var unstaged = snapshot.ModifiedFiles[1];
        Assert.Equal("Controllers/AuthController.cs", unstaged.RelativePath);
        Assert.False(unstaged.IsStaged);

        var renamed = snapshot.ModifiedFiles[2];
        Assert.Equal("Models/UserAccount.cs", renamed.RelativePath);
        Assert.True(renamed.IsStaged);
        Assert.Equal("renamed", renamed.ChangeType);

        var untracked = snapshot.ModifiedFiles[3];
        Assert.Equal("README_DRAFT.md", untracked.RelativePath);
        Assert.False(untracked.IsStaged);
        Assert.Equal("untracked", untracked.ChangeType);
    }
}
