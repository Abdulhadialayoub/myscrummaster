using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using MSM.BL.Concrete;
using MSM.BL.Helpers;
using MSM.BL.Options;
using MSM.COMMON.Dtos;
using MSM.COMMON.Errors;
using MSM.DAL.Concrete.InMemory;
using Xunit;

namespace MSM.Tests;

public class AuthServiceTests
{
    private static (
        AuthService Service,
        InMemoryPersonalAccessTokenRepository Pats,
        InMemoryPasswordResetRepository ResetRepo,
        FakeEmailSender EmailSender,
        FakeTimeProvider Time) CreateSut(bool simulateSmtpConfigured = false)
    {
        var devs = new InMemoryDeveloperRepository();
        var pats = new InMemoryPersonalAccessTokenRepository();
        var resetRepo = new InMemoryPasswordResetRepository();
        var emailSender = new FakeEmailSender(simulateSmtpConfigured);
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 15, 0, 0, TimeSpan.Zero));
        var options = Options.Create(new MsmOptions
        {
            JwtSigningKey = TestSecrets.Get("signing-key")
        });
        var smtpOptions = Options.Create(new SmtpOptions
        {
            Host = simulateSmtpConfigured ? "smtp.example.test" : null,
            AllowDevPreviewCode = !simulateSmtpConfigured
        });
        var service = new AuthService(devs, pats, resetRepo, emailSender, options, smtpOptions, time);
        return (service, pats, resetRepo, emailSender, time);
    }

    [Fact]
    public async Task Register_FirstUserGetsAdmin_SecondGetsDeveloper()
    {
        var (service, _, _, _, _) = CreateSut();

        var firstResult = await service.RegisterAsync(new RegisterRequestDto("first@company.com", TestSecrets.Get("user"), "First"));
        var secondResult = await service.RegisterAsync(new RegisterRequestDto("second@company.com", TestSecrets.Get("user"), "Second"));

        Assert.True(firstResult.IsSuccess);
        Assert.True(secondResult.IsSuccess);
        var first = firstResult.Value!;
        var second = secondResult.Value!;

        Assert.Equal("Admin", first.User.Role);
        Assert.Equal("Developer", second.User.Role);
        Assert.False(string.IsNullOrWhiteSpace(first.AccessToken));

        var duplicateResult = await service.RegisterAsync(new RegisterRequestDto("first@company.com", TestSecrets.Get("user"), "Duplicate"));
        Assert.False(duplicateResult.IsSuccess);
        Assert.Equal(409, duplicateResult.Error?.StatusCode);
        Assert.Equal(ApiErrorCodes.AuthEmailAlreadyExists, duplicateResult.Error?.ErrorCode);
    }

    [Fact]
    public async Task Login_SucceedsWithValidPassword_ReturnsInvalidCredentialsResultWithWrongPassword()
    {
        var (service, _, _, _, _) = CreateSut();
        var reg = await service.RegisterAsync(new RegisterRequestDto("dev@company.com", TestSecrets.Get("strong"), "Dev"));
        Assert.True(reg.IsSuccess);

        var okResult = await service.LoginAsync(new LoginRequestDto("dev@company.com", TestSecrets.Get("strong")));
        Assert.True(okResult.IsSuccess);
        Assert.Equal("dev@company.com", okResult.Value!.User.Email);

        var badResult = await service.LoginAsync(new LoginRequestDto("dev@company.com", "WrongPass"));
        Assert.False(badResult.IsSuccess);
        Assert.Equal(401, badResult.Error?.StatusCode);
        Assert.Equal(ApiErrorCodes.AuthInvalidCredentials, badResult.Error?.ErrorCode);
    }

    [Fact]
    public async Task PersonalAccessToken_StoresOnlyHash_Validates_AndRespectsRevokeAndExpiry()
    {
        var (service, pats, _, _, time) = CreateSut();
        var auth = (await service.RegisterAsync(new RegisterRequestDto("dev@company.com", TestSecrets.Get("strong"), "Dev"))).Value!;

        var created = (await service.CreatePatAsync(auth.User.Id, new CreatePatRequestDto("Laptop", 10))).Value!;
        Assert.StartsWith(AuthService.PatPrefix, created.PlainTextToken);

        var storedList = await pats.GetByDeveloperAsync(auth.User.Id);
        Assert.Single(storedList);
        Assert.NotEqual(created.PlainTextToken, storedList[0].TokenHash);
        Assert.Equal(AuthService.ComputeSha256Hex(created.PlainTextToken), storedList[0].TokenHash);

        var validated = (await service.ValidatePatAsync(created.PlainTextToken)).Value;
        Assert.NotNull(validated);
        Assert.Equal("dev@company.com", validated.Email);

        var revoked = await service.RevokePatAsync(auth.User.Id, created.Id, isAdmin: false);
        Assert.True(revoked);
        Assert.Null((await service.ValidatePatAsync(created.PlainTextToken)).Value);
        Assert.Empty(await service.ListPatsAsync(auth.User.Id));

        var created2 = (await service.CreatePatAsync(auth.User.Id, new CreatePatRequestDto("ShortLived", 1))).Value!;
        time.Advance(TimeSpan.FromDays(2));
        Assert.Null((await service.ValidatePatAsync(created2.PlainTextToken)).Value);
    }

    [Fact]
    public async Task EnsureDefaultAdmin_CreatesNoAccount_WhenPasswordIsNotConfigured()
    {
        var devs = new InMemoryDeveloperRepository();
        var service = new AuthService(
            devs,
            new InMemoryPersonalAccessTokenRepository(),
            new InMemoryPasswordResetRepository(),
            new FakeEmailSender(),
            Options.Create(new MsmOptions { SeedDefaultAdmin = true }),
            Options.Create(new SmtpOptions()),
            new FakeTimeProvider(DateTimeOffset.UnixEpoch));

        await service.EnsureDefaultAdminAsync();

        Assert.Equal(0, await devs.CountAsync());
    }

    [Fact]
    public async Task EnsureDefaultAdmin_UsesDeterministicId_AndStaleAccountReturnsSessionInvalid()
    {
        var devs = new InMemoryDeveloperRepository();
        var pats = new InMemoryPersonalAccessTokenRepository();
        var resetRepo = new InMemoryPasswordResetRepository();
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 15, 0, 0, TimeSpan.Zero));
        var options = Options.Create(new MsmOptions
        {
            SeedDefaultAdmin = true,
            DefaultAdminPassword = $"Test-{Guid.NewGuid():N}",
            JwtSigningKey = TestSecrets.Get("signing-key")
        });
        var service = new AuthService(
            devs,
            pats,
            resetRepo,
            new FakeEmailSender(),
            options,
            Options.Create(new SmtpOptions { AllowDevPreviewCode = true }),
            time);

        await service.EnsureDefaultAdminAsync();
        var profile = await service.GetProfileAsync(AuthService.DefaultAdminId, null, "jwt");
        Assert.NotNull(profile);
        Assert.Equal("admin@msm.local", profile.Email);

        var staleResult = await service.CreatePatAsync(Guid.NewGuid(), new CreatePatRequestDto("Stale", 30));
        Assert.False(staleResult.IsSuccess);
        Assert.Equal(401, staleResult.Error?.StatusCode);
        Assert.Equal(ApiErrorCodes.AuthSessionInvalid, staleResult.Error?.ErrorCode);
    }

    [Fact]
    public async Task EnsureDefaultAdmin_TakesOverTheEmail_ThenKeepsThePasswordTheAdminChose()
    {
        var devs = new InMemoryDeveloperRepository();
        var adminPassword = TestSecrets.Get("seed-admin");
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));
        var service = new AuthService(
            devs,
            new InMemoryPersonalAccessTokenRepository(),
            new InMemoryPasswordResetRepository(),
            new FakeEmailSender(),
            Options.Create(new MsmOptions
            {
                SeedDefaultAdmin = true,
                DefaultAdminEmail = "Owner@company.com",
                DefaultAdminPassword = adminPassword,
                JwtSigningKey = TestSecrets.Get("signing-key")
            }),
            Options.Create(new SmtpOptions()),
            time);
        var strangerPassword = TestSecrets.Get("stranger");
        await service.RegisterAsync(new RegisterRequestDto("first@company.com", TestSecrets.Get("user"), "First"));
        var stranger = (await service.RegisterAsync(new RegisterRequestDto("owner@company.com", strangerPassword, "Stranger"))).Value!;
        var strangerPat = (await service.CreatePatAsync(stranger.User.Id, new CreatePatRequestDto("Laptop", 30))).Value!;
        time.Advance(TimeSpan.FromMinutes(1));

        await service.EnsureDefaultAdminAsync();

        Assert.False((await service.LoginAsync(new LoginRequestDto("owner@company.com", strangerPassword))).IsSuccess);
        Assert.Null((await service.ValidatePatAsync(strangerPat.PlainTextToken)).Value);
        var admin = (await service.LoginAsync(new LoginRequestDto("owner@company.com", adminPassword))).Value!;
        Assert.Equal("Admin", admin.User.Role);

        var chosenPassword = TestSecrets.Get("chosen");
        Assert.True((await service.ChangePasswordAsync(admin.User.Id, new ChangePasswordRequestDto(adminPassword, chosenPassword))).IsSuccess);
        await service.EnsureDefaultAdminAsync();
        Assert.True((await service.LoginAsync(new LoginRequestDto("owner@company.com", chosenPassword))).IsSuccess);
        Assert.Equal(2, await devs.CountAsync());
    }

    [Fact]
    public void TotpHelper_ComputesValidCode_AllowsDrift_AndEncryptsSecretRoundTrip()
    {
        var utcNow = new DateTime(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);
        var secret = TotpHelper.GenerateSecretBase32();
        var uri = TotpHelper.BuildOtpAuthUri("MyScrumMaster", "dev@company.com", secret);

        Assert.StartsWith("otpauth://totp/", uri);
        Assert.Contains($"secret={secret}", uri);

        var code = TotpHelper.ComputeCode(secret, utcNow);
        Assert.Equal(6, code.Length);
        Assert.True(TotpHelper.VerifyCode(secret, code, utcNow));
        Assert.True(TotpHelper.VerifyCode(secret, code, utcNow.AddSeconds(30)));
        Assert.False(TotpHelper.VerifyCode(secret, code, utcNow.AddSeconds(90)));

        var masterKey = TestSecrets.Get("signing-key");
        var protectedSecret = TotpHelper.ProtectSecret(secret, masterKey);
        Assert.NotEqual(secret, protectedSecret);
        Assert.True(TotpHelper.TryUnprotectSecret(protectedSecret, masterKey, out var roundTripped));
        Assert.Equal(secret, roundTripped);
        Assert.False(TotpHelper.TryUnprotectSecret(protectedSecret + "tamper", masterKey, out _));
    }

    [Fact]
    public async Task TwoFactor_SetupEnableLoginChallenge_RecoveryCodes_AndDisable_WorksEndToEnd()
    {
        var (service, _, _, _, time) = CreateSut();
        var reg = (await service.RegisterAsync(new RegisterRequestDto("sec@company.com", TestSecrets.Get("strong"), "Sec"))).Value!;

        var setup = await service.BeginTwoFactorSetupAsync(reg.User.Id);
        Assert.True(setup.IsSuccess);
        var manualKey = setup.Value!.ManualKey;

        var invalidEnable = await service.EnableTwoFactorAsync(reg.User.Id, new EnableTwoFactorRequestDto("000000"));
        Assert.False(invalidEnable.IsSuccess);
        Assert.Equal(ApiErrorCodes.AuthTwoFactorInvalidCode, invalidEnable.Error?.ErrorCode);

        var totpCode = TotpHelper.ComputeCode(manualKey, time.GetUtcNow().UtcDateTime);
        var enabled = await service.EnableTwoFactorAsync(reg.User.Id, new EnableTwoFactorRequestDto(totpCode));
        Assert.True(enabled.IsSuccess);
        Assert.True(enabled.Value!.Enabled);
        Assert.Equal(8, enabled.Value.RecoveryCodes.Count);

        // Login should now require 2FA and return empty AccessToken + challenge token
        var loginChallenge = await service.LoginAsync(new LoginRequestDto("sec@company.com", TestSecrets.Get("strong")));
        Assert.True(loginChallenge.IsSuccess);
        Assert.True(loginChallenge.Value!.RequiresTwoFactor);
        Assert.Equal(string.Empty, loginChallenge.Value.AccessToken);
        Assert.False(string.IsNullOrWhiteSpace(loginChallenge.Value.TwoFactorChallengeToken));

        // Verify with TOTP succeeds in the next 30-second step
        time.Advance(TimeSpan.FromSeconds(30));
        var loginTotpCode = TotpHelper.ComputeCode(manualKey, time.GetUtcNow().UtcDateTime);
        var verifyTotp = await service.VerifyTwoFactorLoginAsync(
            new VerifyTwoFactorLoginRequestDto(loginChallenge.Value.TwoFactorChallengeToken!, loginTotpCode));
        Assert.True(verifyTotp.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(verifyTotp.Value!.AccessToken));
        Assert.True(verifyTotp.Value.User.TwoFactorEnabled);

        // Verify with recovery code succeeds once and consumes it
        var firstRecoveryCode = enabled.Value.RecoveryCodes[0];
        var challenge2 = (await service.LoginAsync(new LoginRequestDto("sec@company.com", TestSecrets.Get("strong")))).Value!.TwoFactorChallengeToken!;
        var verifyRecovery = await service.VerifyTwoFactorLoginAsync(
            new VerifyTwoFactorLoginRequestDto(challenge2, firstRecoveryCode));
        Assert.True(verifyRecovery.IsSuccess);

        var statusAfterRecovery = (await service.GetTwoFactorStatusAsync(reg.User.Id)).Value!;
        Assert.Equal(7, statusAfterRecovery.RemainingRecoveryCodes);

        // Reusing the same recovery code fails
        var reuseRecovery = await service.VerifyTwoFactorLoginAsync(
            new VerifyTwoFactorLoginRequestDto(challenge2, firstRecoveryCode));
        Assert.False(reuseRecovery.IsSuccess);
        Assert.Equal(ApiErrorCodes.AuthTwoFactorInvalidCode, reuseRecovery.Error?.ErrorCode);

        // Regenerate recovery codes requires current password + valid fresh TOTP
        time.Advance(TimeSpan.FromSeconds(30));
        var regenCode = TotpHelper.ComputeCode(manualKey, time.GetUtcNow().UtcDateTime);
        var regenResult = await service.RegenerateRecoveryCodesAsync(
            reg.User.Id,
            new RegenerateRecoveryCodesRequestDto(TestSecrets.Get("strong"), regenCode));
        Assert.True(regenResult.IsSuccess);
        Assert.Equal(8, regenResult.Value!.RecoveryCodes.Count);

        // Wrong password cannot disable 2FA
        time.Advance(TimeSpan.FromSeconds(30));
        var disableCode = TotpHelper.ComputeCode(manualKey, time.GetUtcNow().UtcDateTime);
        var disableBadPass = await service.DisableTwoFactorAsync(
            reg.User.Id,
            new DisableTwoFactorRequestDto(TestSecrets.Get("wrong"), disableCode));
        Assert.False(disableBadPass.IsSuccess);
        Assert.Equal(ApiErrorCodes.AuthCurrentPasswordInvalid, disableBadPass.Error?.ErrorCode);

        // Valid password + TOTP disables 2FA
        var disableOk = await service.DisableTwoFactorAsync(
            reg.User.Id,
            new DisableTwoFactorRequestDto(TestSecrets.Get("strong"), disableCode));
        Assert.True(disableOk.IsSuccess);

        var normalLogin = await service.LoginAsync(new LoginRequestDto("sec@company.com", TestSecrets.Get("strong")));
        Assert.True(normalLogin.IsSuccess);
        Assert.False(normalLogin.Value!.RequiresTwoFactor);
        Assert.False(string.IsNullOrWhiteSpace(normalLogin.Value.AccessToken));
    }

    [Fact]
    public async Task ForgotAndResetPassword_SupportsDevPreview_Lockout_Expiry_AndChangePassword()
    {
        var (service, _, _, emailSender, time) = CreateSut();
        var reg = (await service.RegisterAsync(new RegisterRequestDto("reset@company.com", TestSecrets.Get("initial"), "Reset"))).Value!;

        // Anti-enumeration for unknown email
        var unknownRes = await service.RequestPasswordResetAsync(new ForgotPasswordRequestDto("missing@company.com"));
        Assert.True(unknownRes.IsSuccess);
        Assert.Null(unknownRes.Value!.DevPreviewCode);
        Assert.NotNull(unknownRes.Value.ExpiresAtUtc);
        Assert.Empty(emailSender.SentCodes);

        // Valid email gets code + DevPreviewCode when SMTP is not configured
        var knownRes = await service.RequestPasswordResetAsync(new ForgotPasswordRequestDto("reset@company.com"));
        Assert.True(knownRes.IsSuccess);
        Assert.NotNull(knownRes.Value!.DevPreviewCode);
        Assert.Single(emailSender.SentCodes);

        var code = knownRes.Value.DevPreviewCode!;

        // 5 failed attempts lock out the reset code
        for (var i = 0; i < 5; i++)
        {
            var badAttempt = await service.ResetPasswordAsync(
                new ResetPasswordRequestDto("reset@company.com", "999999", TestSecrets.Get("newstrong")));
            Assert.False(badAttempt.IsSuccess);
            Assert.Equal(ApiErrorCodes.AuthResetCodeInvalid, badAttempt.Error?.ErrorCode);
        }

        // Old code can no longer be used even if correct after lockout
        var lockedOutAttempt = await service.ResetPasswordAsync(
            new ResetPasswordRequestDto("reset@company.com", code, TestSecrets.Get("newstrong")));
        Assert.False(lockedOutAttempt.IsSuccess);
        Assert.Equal(ApiErrorCodes.AuthResetCodeExpired, lockedOutAttempt.Error?.ErrorCode);

        // Request a new code and verify 15-minute expiry
        var secondReq = await service.RequestPasswordResetAsync(new ForgotPasswordRequestDto("reset@company.com"));
        var freshCode = secondReq.Value!.DevPreviewCode!;
        time.Advance(TimeSpan.FromMinutes(16));
        var expiredAttempt = await service.ResetPasswordAsync(
            new ResetPasswordRequestDto("reset@company.com", freshCode, TestSecrets.Get("newstrong")));
        Assert.False(expiredAttempt.IsSuccess);
        Assert.Equal(ApiErrorCodes.AuthResetCodeExpired, expiredAttempt.Error?.ErrorCode);

        // Request third code and reset successfully
        var thirdReq = await service.RequestPasswordResetAsync(new ForgotPasswordRequestDto("reset@company.com"));
        var validCode = thirdReq.Value!.DevPreviewCode!;
        var resetOk = await service.ResetPasswordAsync(
            new ResetPasswordRequestDto("reset@company.com", validCode, TestSecrets.Get("updated")));
        Assert.True(resetOk.IsSuccess);

        // Old password fails, new password succeeds
        var oldPassLogin = await service.LoginAsync(new LoginRequestDto("reset@company.com", TestSecrets.Get("initial")));
        Assert.False(oldPassLogin.IsSuccess);
        var newPassLogin = await service.LoginAsync(new LoginRequestDto("reset@company.com", TestSecrets.Get("updated")));
        Assert.True(newPassLogin.IsSuccess);

        // ChangePassword rejects wrong current password, succeeds with valid current password
        var badChange = await service.ChangePasswordAsync(
            reg.User.Id,
            new ChangePasswordRequestDto(TestSecrets.Get("wrong-current"), TestSecrets.Get("final")));
        Assert.False(badChange.IsSuccess);
        Assert.Equal(ApiErrorCodes.AuthCurrentPasswordInvalid, badChange.Error?.ErrorCode);

        var goodChange = await service.ChangePasswordAsync(
            reg.User.Id,
            new ChangePasswordRequestDto(TestSecrets.Get("updated"), TestSecrets.Get("final")));
        Assert.True(goodChange.IsSuccess);
        Assert.True((await service.LoginAsync(new LoginRequestDto("reset@company.com", TestSecrets.Get("final")))).IsSuccess);
    }

    [Fact]
    public async Task UpdateProfile_UpdatesDisplayNameAndAzureUniqueName_AndRejectsStaleUser()
    {
        var (service, _, _, _, time) = CreateSut();
        var reg = (await service.RegisterAsync(new RegisterRequestDto("profile@company.com", TestSecrets.Get("strong"), "Initial"))).Value!;

        time.Advance(TimeSpan.FromMinutes(10));
        var updated = await service.UpdateProfileAsync(
            reg.User.Id,
            new UpdateProfileRequestDto("  Yeni Ad  ", "  azure.dev@company.com  "),
            reg.User.Email,
            "jwt");

        Assert.True(updated.IsSuccess);
        Assert.Equal("Yeni Ad", updated.Value!.DisplayName);
        Assert.Equal("azure.dev@company.com", updated.Value.AzureUniqueName);
        Assert.Equal(new DateTime(2026, 12, 8, 15, 0, 0, DateTimeKind.Utc), updated.Value.CreatedAtUtc);
        Assert.Equal(new DateTime(2026, 12, 8, 15, 10, 0, DateTimeKind.Utc), updated.Value.LastSeenAtUtc);

        var stale = await service.UpdateProfileAsync(
            Guid.NewGuid(),
            new UpdateProfileRequestDto("Test", null));
        Assert.False(stale.IsSuccess);
        Assert.Equal(401, stale.Error?.StatusCode);
        Assert.Equal(ApiErrorCodes.AuthSessionInvalid, stale.Error?.ErrorCode);
    }

    [Fact]
    public async Task TwoFactor_RejectsReplayedTotpCodeWithinSameWindow()
    {
        var (service, _, _, _, time) = CreateSut();
        var reg = (await service.RegisterAsync(new RegisterRequestDto("replay@company.com", TestSecrets.Get("strong"), "Replay"))).Value!;

        var setup = (await service.BeginTwoFactorSetupAsync(reg.User.Id)).Value!;
        var enableCode = TotpHelper.ComputeCode(setup.ManualKey, time.GetUtcNow().UtcDateTime);
        Assert.True((await service.EnableTwoFactorAsync(reg.User.Id, new EnableTwoFactorRequestDto(enableCode))).IsSuccess);

        // Reusing the exact enable code for login in the same 30s window must fail
        var challenge1 = (await service.LoginAsync(new LoginRequestDto("replay@company.com", TestSecrets.Get("strong")))).Value!.TwoFactorChallengeToken!;
        var replayFromEnable = await service.VerifyTwoFactorLoginAsync(
            new VerifyTwoFactorLoginRequestDto(challenge1, enableCode));
        Assert.False(replayFromEnable.IsSuccess);
        Assert.Equal(ApiErrorCodes.AuthTwoFactorInvalidCode, replayFromEnable.Error?.ErrorCode);

        // Fresh code in next 30s step succeeds once, then replay in the same step fails
        time.Advance(TimeSpan.FromSeconds(30));
        var step2Code = TotpHelper.ComputeCode(setup.ManualKey, time.GetUtcNow().UtcDateTime);
        var firstLogin = await service.VerifyTwoFactorLoginAsync(
            new VerifyTwoFactorLoginRequestDto(challenge1, step2Code));
        Assert.True(firstLogin.IsSuccess);

        var challenge2 = (await service.LoginAsync(new LoginRequestDto("replay@company.com", TestSecrets.Get("strong")))).Value!.TwoFactorChallengeToken!;
        var replayedLogin = await service.VerifyTwoFactorLoginAsync(
            new VerifyTwoFactorLoginRequestDto(challenge2, step2Code));
        Assert.False(replayedLogin.IsSuccess);
        Assert.Equal(ApiErrorCodes.AuthTwoFactorInvalidCode, replayedLogin.Error?.ErrorCode);
    }

    [Fact]
    public async Task PasswordChangeAndReset_SetsTokensValidAfterUtc_AndInvalidatesOlderPats()
    {
        var devs = new InMemoryDeveloperRepository();
        var pats = new InMemoryPersonalAccessTokenRepository();
        var resetRepo = new InMemoryPasswordResetRepository();
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 15, 0, 0, TimeSpan.Zero));
        var options = Options.Create(new MsmOptions
        {
            JwtSigningKey = TestSecrets.Get("signing-key")
        });
        var service = new AuthService(
            devs,
            pats,
            resetRepo,
            new FakeEmailSender(),
            options,
            Options.Create(new SmtpOptions { AllowDevPreviewCode = true }),
            time);

        var reg = (await service.RegisterAsync(new RegisterRequestDto("revoke@company.com", TestSecrets.Get("initial"), "Revoke"))).Value!;
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(reg.AccessToken);
        Assert.Contains(jwt.Claims, c => c.Type == JwtRegisteredClaimNames.Iat);

        var patBeforeChange = (await service.CreatePatAsync(reg.User.Id, new CreatePatRequestDto("OldCLI", 30))).Value!;
        Assert.NotNull((await service.ValidatePatAsync(patBeforeChange.PlainTextToken)).Value);

        time.Advance(TimeSpan.FromMinutes(2));
        var changeResult = await service.ChangePasswordAsync(
            reg.User.Id,
            new ChangePasswordRequestDto(TestSecrets.Get("initial"), TestSecrets.Get("changed")));
        Assert.True(changeResult.IsSuccess);

        var devAfterChange = await devs.GetByIdAsync(reg.User.Id);
        Assert.Equal(time.GetUtcNow().UtcDateTime, devAfterChange?.TokensValidAfterUtc);
        Assert.Null((await service.ValidatePatAsync(patBeforeChange.PlainTextToken)).Value);

        var patAfterChange = (await service.CreatePatAsync(reg.User.Id, new CreatePatRequestDto("NewCLI", 30))).Value!;
        Assert.NotNull((await service.ValidatePatAsync(patAfterChange.PlainTextToken)).Value);

        time.Advance(TimeSpan.FromMinutes(2));
        var resetReq = (await service.RequestPasswordResetAsync(new ForgotPasswordRequestDto("revoke@company.com"))).Value!;
        var resetResult = await service.ResetPasswordAsync(
            new ResetPasswordRequestDto("revoke@company.com", resetReq.DevPreviewCode!, TestSecrets.Get("reset")));
        Assert.True(resetResult.IsSuccess);

        var devAfterReset = await devs.GetByIdAsync(reg.User.Id);
        Assert.Equal(time.GetUtcNow().UtcDateTime, devAfterReset?.TokensValidAfterUtc);
        Assert.Null((await service.ValidatePatAsync(patAfterChange.PlainTextToken)).Value);
    }

    [Fact]
    public async Task TwoFactor_UsesSeparateDataProtectionKey_WithJwtSigningKeyFallback()
    {
        var jwtKey = TestSecrets.Get("jwt-key");
        var dpKey = TestSecrets.Get("data-protection-key");

        var devs = new InMemoryDeveloperRepository();
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 15, 0, 0, TimeSpan.Zero));
        var options = Options.Create(new MsmOptions
        {
            JwtSigningKey = jwtKey,
            DataProtectionKey = dpKey
        });
        var service = new AuthService(
            devs,
            new InMemoryPersonalAccessTokenRepository(),
            new InMemoryPasswordResetRepository(),
            new FakeEmailSender(),
            options,
            Options.Create(new SmtpOptions { AllowDevPreviewCode = true }),
            time);

        var reg = (await service.RegisterAsync(new RegisterRequestDto("dpkey@company.com", TestSecrets.Get("strong"), "DP"))).Value!;
        var setup = (await service.BeginTwoFactorSetupAsync(reg.User.Id)).Value!;
        var enableCode = TotpHelper.ComputeCode(setup.ManualKey, time.GetUtcNow().UtcDateTime);
        Assert.True((await service.EnableTwoFactorAsync(reg.User.Id, new EnableTwoFactorRequestDto(enableCode))).IsSuccess);

        var stored = await devs.GetByIdAsync(reg.User.Id);
        Assert.NotNull(stored?.TwoFactorSecretProtected);
        Assert.True(TotpHelper.TryUnprotectSecret(stored!.TwoFactorSecretProtected, dpKey, out var decryptedWithDp));
        Assert.Equal(setup.ManualKey, decryptedWithDp);
        Assert.False(TotpHelper.TryUnprotectSecret(stored.TwoFactorSecretProtected, jwtKey, out _));

        // Simulate legacy secret encrypted with JwtSigningKey before DataProtectionKey was set
        stored.TwoFactorSecretProtected = TotpHelper.ProtectSecret(setup.ManualKey, jwtKey);
        await devs.UpdateAsync(stored);

        time.Advance(TimeSpan.FromSeconds(30));
        var challenge = (await service.LoginAsync(new LoginRequestDto("dpkey@company.com", TestSecrets.Get("strong")))).Value!.TwoFactorChallengeToken!;
        var legacyCode = TotpHelper.ComputeCode(setup.ManualKey, time.GetUtcNow().UtcDateTime);
        var verifyLegacy = await service.VerifyTwoFactorLoginAsync(
            new VerifyTwoFactorLoginRequestDto(challenge, legacyCode));
        Assert.True(verifyLegacy.IsSuccess);
    }

    [Fact]
    public async Task ConnectDevice_NeedsTheVerifier_AndExpires()
    {
        var (service, _, _, _, time) = CreateSut();
        var user = (await service.RegisterAsync(new RegisterRequestDto("dev@company.com", TestSecrets.Get("user"), "Dev"))).Value!.User;
        var verifier = TestSecrets.Get("a-long-verifier-for-this-test");
        var challenge = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(verifier))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var approval = (await service.ApproveDeviceAsync(user.Id, new ApproveDeviceRequestDto(challenge, "My PC"))).Value!;

        Assert.False((await service.ConnectDeviceAsync(new ConnectDeviceRequestDto(approval.Code, verifier + "x"))).IsSuccess);

        var created = (await service.ConnectDeviceAsync(new ConnectDeviceRequestDto(approval.Code, verifier))).Value!;
        Assert.Equal("Tray on My PC", created.Name);
        Assert.Equal(user.Id, (await service.ValidatePatAsync(created.PlainTextToken)).Value?.Id);

        time.Advance(TimeSpan.FromMinutes(3));
        Assert.False((await service.ConnectDeviceAsync(new ConnectDeviceRequestDto(approval.Code, verifier))).IsSuccess);
    }
}
