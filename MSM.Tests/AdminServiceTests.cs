using Microsoft.Extensions.Options;
using MSM.BL.Concrete;
using MSM.BL.Options;
using MSM.COMMON.Dtos;
using MSM.COMMON.Errors;
using MSM.DAL.Concrete.InMemory;
using Xunit;

namespace MSM.Tests;

public class AdminServiceTests
{
    private static (AdminService AdminService, AuthService AuthService, ProjectService ProjectService) CreateSut()
    {
        var devs = new InMemoryDeveloperRepository();
        var pats = new InMemoryPersonalAccessTokenRepository();
        var projectsRepo = new InMemoryProjectRepository();
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
        var options = Options.Create(new BrainOptions
        {
            JwtSigningKey = TestSecrets.Get("signing-key")
        });

        var workStore = new InMemoryActiveWorkStore(options, time);
        var auth = new AuthService(
            devs,
            pats,
            new InMemoryPasswordResetRepository(),
            new FakeEmailSender(),
            options,
            Options.Create(new SmtpOptions { AllowDevPreviewCode = true }),
            time);
        var projects = new ProjectService(projectsRepo, devs, new NullBrainNotificationPublisher(), new InMemoryActiveWorkStore(options, time), options, time);
        var admin = new AdminService(devs, projectsRepo, workStore);
        return (admin, auth, projects);
    }

    [Fact]
    public async Task GetOverview_And_RoleTransitions_EnforceLastAdminGuard()
    {
        var (adminService, authService, projectService) = CreateSut();

        var firstAdmin = (await authService.RegisterAsync(new RegisterRequestDto("admin@company.com", TestSecrets.Get("user"), "Admin"))).Value!;
        var devUser = (await authService.RegisterAsync(new RegisterRequestDto("dev@company.com", TestSecrets.Get("user"), "Dev"))).Value!;
        await projectService.CreateProjectAsync(
            firstAdmin.User.Id,
            firstAdmin.User.Email,
            firstAdmin.User.DisplayName,
            new CreateProjectRequestDto("Core", "core-api", null));

        var overview = await adminService.GetOverviewAsync();
        Assert.Equal(2, overview.TotalUsers);
        Assert.Equal(1, overview.AdminCount);
        Assert.Equal(1, overview.TotalProjects);

        // Cannot demote the sole Admin
        var demoteLastResult = await adminService.UpdateUserRoleAsync(firstAdmin.User.Id, "Developer");
        Assert.False(demoteLastResult.IsSuccess);
        Assert.Equal(409, demoteLastResult.Error?.StatusCode);
        Assert.Equal(ApiErrorCodes.AdminLastAccountProtected, demoteLastResult.Error?.ErrorCode);

        // Promote second user to Admin
        var promoteResult = await adminService.UpdateUserRoleAsync(devUser.User.Id, "Admin");
        Assert.True(promoteResult.IsSuccess);
        Assert.Equal("Admin", promoteResult.Value!.Role);

        // Now demoting first Admin succeeds because 2 Admins exist
        var demoteResult = await adminService.UpdateUserRoleAsync(firstAdmin.User.Id, "Developer");
        Assert.True(demoteResult.IsSuccess);
        Assert.Equal("Developer", demoteResult.Value!.Role);

        // Unknown ID returns 404 USER_NOT_FOUND
        var missingResult = await adminService.UpdateUserRoleAsync(Guid.NewGuid(), "Admin");
        Assert.False(missingResult.IsSuccess);
        Assert.Equal(404, missingResult.Error?.StatusCode);
        Assert.Equal(ApiErrorCodes.UserNotFound, missingResult.Error?.ErrorCode);
    }
}
