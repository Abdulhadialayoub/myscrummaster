using MSM.CLI.Watcher;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;
using Xunit;

namespace MSM.Tests;

public class ConflictDetectorTests
{
    private static DeveloperActivitySummaryDto Dev(
        string name, string repo, string? modified, string? planned = null, ActivityStatus status = ActivityStatus.Active)
        => new($"{name}@company.com", name, repo, "main", status,
            modified is null ? [] : [new ActiveFileDto(modified, DateTime.UnixEpoch, false, "modified")],
            null, planned is null ? [] : [planned], DateTime.UnixEpoch);

    [Fact]
    public void Detect_MatchesSameFileInSameRepository_IncludingPlannedFiles()
    {
        var conflicts = ConflictDetector.Detect(
        [
            Dev("Sara", "shop", @".\src\Auth.cs"),
            Dev("Ali", "Shop", null, planned: "src/auth.cs"),
            Dev("Omar", "other", "src/Auth.cs"),
            Dev("Lina", "shop", "src/Auth.cs", status: ActivityStatus.Stale)
        ]);

        var conflict = Assert.Single(conflicts);
        Assert.Equal("src/Auth.cs", conflict.File);
        Assert.True(conflict.Involves("SARA@company.com"));
        Assert.False(conflict.Involves("omar@company.com"));
        Assert.Equal("Ali", conflict.NamesExcept("sara@company.com"));
    }

    [Fact]
    public void Detect_IgnoresOneDeveloperReportedTwice()
        => Assert.Empty(ConflictDetector.Detect([Dev("Sara", "shop", "a.cs"), Dev("sara", "shop", "a.cs", "a.cs")]));
}
