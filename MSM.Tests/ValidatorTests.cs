using MSM.BL.Validators;
using MSM.COMMON.Dtos;
using Xunit;

namespace MSM.Tests;

public class ValidatorTests
{
    [Fact]
    public void HeartbeatValidator_RejectsInvalidEmail_AndAcceptsValidPayload()
    {
        var validator = new DeveloperHeartbeatValidator();

        var invalid = validator.Validate(new DeveloperHeartbeatDto(
            "not-an-email",
            "Dev",
            "Repo",
            "main",
            [],
            DateTime.UtcNow));
        Assert.False(invalid.IsValid);

        var valid = validator.Validate(new DeveloperHeartbeatDto(
            "dev@company.com",
            "Dev",
            "Repo",
            "feature/auth",
            [new ActiveFileDto("Services/AuthService.cs", DateTime.UtcNow, true)],
            DateTime.UtcNow));
        Assert.True(valid.IsValid);
    }

    [Fact]
    public void CreatePatValidator_RejectsInvalidExpiryDays_AndShortName()
    {
        var validator = new CreatePatRequestValidator();

        Assert.False(validator.Validate(new CreatePatRequestDto("A", 10)).IsValid);
        Assert.False(validator.Validate(new CreatePatRequestDto("ValidName", 400)).IsValid);
        Assert.True(validator.Validate(new CreatePatRequestDto("Work CLI", 90)).IsValid);
    }
}
