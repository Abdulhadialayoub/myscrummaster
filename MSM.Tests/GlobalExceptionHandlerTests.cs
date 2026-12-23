using System.Net.Sockets;
using System.Text.Json;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using MSM.COMMON.Errors;
using MSM.UI.Middleware;
using Xunit;

namespace MSM.Tests;

public class GlobalExceptionHandlerTests
{
    private static async Task<(int StatusCode, JsonElement Body)> ExecuteHandlerAsync(
        Exception exception,
        string environmentName)
    {
        var handler = new GlobalExceptionHandler(
            new FakeHostEnvironment { EnvironmentName = environmentName },
            NullLogger<GlobalExceptionHandler>.Instance);

        var context = new DefaultHttpContext();
        context.Request.Path = "/api/auth/login";
        context.TraceIdentifier = "trace-123";
        context.Response.Body = new MemoryStream();

        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);
        Assert.True(handled);

        context.Response.Body.Position = 0;
        using var doc = await JsonDocument.ParseAsync(context.Response.Body);
        return (context.Response.StatusCode, doc.RootElement.Clone());
    }

    [Fact]
    public async Task MsmException_ReturnsConfiguredStatusCodeAndErrorCode()
    {
        var (status, body) = await ExecuteHandlerAsync(
            new MsmException(ApiErrorCodes.ProjectAccessDenied, StatusCodes.Status403Forbidden, "Forbidden action."),
            Environments.Production);

        Assert.Equal(StatusCodes.Status403Forbidden, status);
        Assert.Equal(ApiErrorCodes.ProjectAccessDenied, body.GetProperty("errorCode").GetString());
        Assert.Equal("trace-123", body.GetProperty("correlationId").GetString());
    }

    [Fact]
    public async Task InvalidCredentials_Returns401WithAuthErrorCode()
    {
        var (status, body) = await ExecuteHandlerAsync(
            new UnauthorizedAccessException("Invalid email or password."),
            Environments.Production);

        Assert.Equal(StatusCodes.Status401Unauthorized, status);
        Assert.Equal(ApiErrorCodes.AuthInvalidCredentials, body.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task ProjectPermissionDenied_Returns403WithProjectAccessDeniedCode()
    {
        var (status, body) = await ExecuteHandlerAsync(
            new UnauthorizedAccessException("You are not a member of this project."),
            Environments.Production);

        Assert.Equal(StatusCodes.Status403Forbidden, status);
        Assert.Equal(ApiErrorCodes.ProjectAccessDenied, body.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task DuplicateEmail_Returns409WithAuthEmailAlreadyExistsCode()
    {
        var (status, body) = await ExecuteHandlerAsync(
            new InvalidOperationException("A developer with email 'a@b.com' is already registered."),
            Environments.Production);

        Assert.Equal(StatusCodes.Status409Conflict, status);
        Assert.Equal(ApiErrorCodes.AuthEmailAlreadyExists, body.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task ValidationException_Returns400WithValidationErrorCode()
    {
        var ex = new ValidationException([new ValidationFailure("Email", "Email is required.")]);
        var (status, body) = await ExecuteHandlerAsync(ex, Environments.Production);

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        Assert.Equal(ApiErrorCodes.ValidationError, body.GetProperty("errorCode").GetString());
        Assert.Equal("trace-123", body.GetProperty("correlationId").GetString());
    }

    [Fact]
    public async Task DatabaseSocketException_Returns503WithDatabaseUnavailableCode()
    {
        var (status, body) = await ExecuteHandlerAsync(
            new InvalidOperationException("Transient wrapper", new SocketException((int)SocketError.ConnectionRefused)),
            Environments.Production);

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, status);
        Assert.Equal(ApiErrorCodes.DatabaseUnavailable, body.GetProperty("errorCode").GetString());
        Assert.Equal("Database service is currently unavailable.", body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task UnhandledException_InProduction_Returns500WithoutLeakingInternalDetails()
    {
        var (status, body) = await ExecuteHandlerAsync(
            new Exception("Sensitive connection detail"),
            Environments.Production);

        Assert.Equal(StatusCodes.Status500InternalServerError, status);
        Assert.Equal(ApiErrorCodes.InternalServerError, body.GetProperty("errorCode").GetString());
        Assert.Equal("An unexpected error occurred.", body.GetProperty("detail").GetString());
        Assert.Equal("trace-123", body.GetProperty("correlationId").GetString());
    }

    private sealed class FakeHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "MSM.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
