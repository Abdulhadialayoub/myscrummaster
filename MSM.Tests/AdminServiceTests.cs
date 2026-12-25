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
        var options = Options.Create(new MsmOptions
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
        var projects = new ProjectService(projectsRepo, devs, new NullTeamNotificationPublisher(), new InMemoryActiveWorkStore(options, time), options, time);
        var admin = new AdminService(devs, projectsRepo, workStore, time);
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

    [Fact]
    public async Task DisabledUser_CannotSignInOrUseTokens_UntilEnabledAgain()
    {
        var (adminService, authService, _) = CreateSut();
        var password = TestSecrets.Get("user");
        var admin = (await authService.RegisterAsync(new RegisterRequestDto("admin@company.com", password, "Admin"))).Value!.User;
        var dev = (await authService.RegisterAsync(new RegisterRequestDto("dev@company.com", password, "Dev"))).Value!.User;
        var pat = (await authService.CreatePatAsync(dev.Id, new CreatePatRequestDto("Laptop", 30))).Value!.PlainTextToken;

        Assert.NotNull((await adminService.SetUserDisabledAsync(dev.Id, true, admin.Id)).Value!.DisabledAtUtc);

        var login = await authService.LoginAsync(new LoginRequestDto("dev@company.com", password));
        Assert.Equal(ApiErrorCodes.AuthAccountDisabled, login.Error?.ErrorCode);
        var wrongPassword = await authService.LoginAsync(new LoginRequestDto("dev@company.com", TestSecrets.Get("other")));
        Assert.Equal(ApiErrorCodes.AuthInvalidCredentials, wrongPassword.Error?.ErrorCode);
        Assert.Equal(ApiErrorCodes.AuthAccountDisabled, (await authService.ValidatePatAsync(pat)).Error?.ErrorCode);

        await adminService.SetUserDisabledAsync(dev.Id, false, admin.Id);
        Assert.True((await authService.LoginAsync(new LoginRequestDto("dev@company.com", password))).IsSuccess);
        Assert.NotNull((await authService.ValidatePatAsync(pat)).Value);
    }

    [Fact]
    public async Task Admin_CannotLockEveryoneOut()
    {
        var (adminService, authService, _) = CreateSut();
        var admin = (await authService.RegisterAsync(new RegisterRequestDto("admin@company.com", TestSecrets.Get("user"), "Admin"))).Value!.User;
        var second = (await authService.RegisterAsync(new RegisterRequestDto("second@company.com", TestSecrets.Get("user"), "Second"))).Value!.User;
        await adminService.UpdateUserRoleAsync(second.Id, "Admin");
        await adminService.SetUserDisabledAsync(second.Id, true, admin.Id);

        Assert.Equal(ApiErrorCodes.AdminOwnAccountProtected, (await adminService.SetUserDisabledAsync(admin.Id, true, admin.Id)).Error?.ErrorCode);
        Assert.Equal(ApiErrorCodes.AdminOwnAccountProtected, (await adminService.DeleteUserAsync(admin.Id, admin.Id)).Error?.ErrorCode);
        // A disabled Admin does not count as a remaining one.
        Assert.Equal(ApiErrorCodes.AdminLastAccountProtected, (await adminService.UpdateUserRoleAsync(admin.Id, "Developer")).Error?.ErrorCode);
    }

    [Fact]
    public async Task CreatedUser_SignsInWithTheTemporaryPassword_AndIsRemovedFromProjectsOnDelete()
    {
        var (adminService, authService, projectService) = CreateSut();
        var admin = (await authService.RegisterAsync(new RegisterRequestDto("admin@company.com", TestSecrets.Get("user"), "Admin"))).Value!.User;
        var request = new CreateUserRequestDto("New@Company.com", "New Dev", "Developer");
        var created = (await adminService.CreateUserAsync(request)).Value!;

        var login = await authService.LoginAsync(new LoginRequestDto("new@company.com", created.TemporaryPassword));
        Assert.Equal("Developer", login.Value!.User.Role);
        Assert.Equal(ApiErrorCodes.AuthEmailAlreadyExists, (await adminService.CreateUserAsync(request)).Error?.ErrorCode);

        var owned = (await projectService.CreateProjectAsync(
            created.User.Id, created.User.Email, created.User.DisplayName, new CreateProjectRequestDto("Own", "own-api", null))).Value!;
        Assert.Equal(ApiErrorCodes.UserOwnsProject, (await adminService.DeleteUserAsync(created.User.Id, admin.Id)).Error?.ErrorCode);
        await projectService.DeleteProjectAsync(owned.Id, admin.Id, admin.Email, isGlobalAdmin: true);

        var shared = (await projectService.CreateProjectAsync(
            admin.Id, admin.Email, admin.DisplayName, new CreateProjectRequestDto("Shared", "shared-api", null))).Value!;
        await projectService.JoinByInviteCodeAsync(created.User.Id, created.User.Email, created.User.DisplayName, shared.InviteCode);

        Assert.True((await adminService.DeleteUserAsync(created.User.Id, admin.Id)).IsSuccess);
        var overview = await adminService.GetOverviewAsync();
        Assert.Equal(admin.Id, Assert.Single(overview.Users).Id);
        Assert.Equal(1, Assert.Single(overview.Projects).MemberCount);
    }
}
