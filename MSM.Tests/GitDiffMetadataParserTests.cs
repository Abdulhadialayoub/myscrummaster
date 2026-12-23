using MSM.CLI.Git;
using Xunit;

namespace MSM.Tests;

public class GitDiffMetadataParserTests
{
    [Fact]
    public void ParseNumstatAndSymbols_ExtractsLineCountsAndMethodNames_WithoutRawCode()
    {
        const string numstat = """
        42	8	Services/AuthService.cs
        12	0	Controllers/AuthController.cs
        """;

        const string diffZero = """
        diff --git a/Services/AuthService.cs b/Services/AuthService.cs
        index 111..222 100644
        --- a/Services/AuthService.cs
        +++ b/Services/AuthService.cs
        @@ -24,0 +25,10 @@ public async Task<AuthResponseDto> LoginAsync(LoginRequestDto request)
        +    // body
        @@ -50,2 +60,5 @@ private async Task<string> RefreshTokenAsync(string token)
        +    // body
        diff --git a/Controllers/AuthController.cs b/Controllers/AuthController.cs
        --- a/Controllers/AuthController.cs
        +++ b/Controllers/AuthController.cs
        @@ -12,0 +13,8 @@ public class AuthController : ControllerBase
        +    // body
        """;

        var stats = GitDiffMetadataParser.ParseNumstat(numstat);
        Assert.Equal(42, stats["Services/AuthService.cs"].LinesAdded);
        Assert.Equal(8, stats["Services/AuthService.cs"].LinesDeleted);
        Assert.Equal(12, stats["Controllers/AuthController.cs"].LinesAdded);

        var symbols = GitDiffMetadataParser.ParseTouchedSymbols(diffZero);
        Assert.Equal(["LoginAsync", "RefreshTokenAsync"], symbols["Services/AuthService.cs"]);
        Assert.Equal(["AuthController"], symbols["Controllers/AuthController.cs"]);
    }

    [Fact]
    public void ParseNumstatAndSymbols_HandlesRenames_DeletedFiles_AndFiltersControlKeywords()
    {
        const string numstat = """
        10	4	Services/{OldAuth.cs => NewAuth.cs}
        3	1	Legacy.cs => Modern/NewFile.cs
        """;

        const string diffZero = """
        diff --git a/Services/NewAuth.cs b/Services/NewAuth.cs
        --- a/Services/NewAuth.cs
        +++ b/Services/NewAuth.cs
        @@ -10,0 +11,3 @@ if (user is null)
        +    return;
        @@ -20,0 +21,3 @@ public async Task VerifyAsync()
        +    // body
        diff --git a/Services/Deleted.cs b/Services/Deleted.cs
        --- a/Services/Deleted.cs
        +++ /dev/null
        @@ -1,5 +0,0 @@ public void DeletedMethod()
        -    // removed
        """;

        var stats = GitDiffMetadataParser.ParseNumstat(numstat);
        Assert.Equal(10, stats["Services/NewAuth.cs"].LinesAdded);
        Assert.Equal(3, stats["Modern/NewFile.cs"].LinesAdded);

        var symbols = GitDiffMetadataParser.ParseTouchedSymbols(diffZero);
        Assert.Equal(["VerifyAsync"], symbols["Services/NewAuth.cs"]);
        Assert.DoesNotContain("DeletedMethod", symbols["Services/NewAuth.cs"]);
        Assert.DoesNotContain("if", symbols["Services/NewAuth.cs"]);
    }
}
