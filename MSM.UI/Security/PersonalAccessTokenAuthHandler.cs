using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using MSM.BL.Abstract;
using MSM.BL.Concrete;
using MSM.BL.Options;

namespace MSM.UI.Security;

public class PersonalAccessTokenAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> schemeOptions,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IAuthService authService,
    IOptions<BrainOptions> brainOptions)
    : AuthenticationHandler<AuthenticationSchemeOptions>(schemeOptions, logger, encoder)
{
    public const string SchemeName = "PAT";
    public const string ApiKeyHeaderName = "X-MSM-Api-Key";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var token = ExtractToken(Request);
        if (string.IsNullOrWhiteSpace(token))
            return AuthenticateResult.NoResult();

        if (token.StartsWith(AuthService.PatPrefix, StringComparison.Ordinal))
        {
            var developer = await authService.ValidatePatAsync(token, Context.RequestAborted);
            if (developer is null)
                return AuthenticateResult.Fail("Invalid, expired, or revoked personal access token.");

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, developer.Id.ToString()),
                new(ClaimTypes.Email, developer.Email),
                new(ClaimTypes.Role, developer.Role),
                new("auth_method", "pat")
            };

            if (!string.IsNullOrWhiteSpace(developer.DisplayName))
                claims.Add(new Claim(ClaimTypes.Name, developer.DisplayName));

            var identity = new ClaimsIdentity(claims, SchemeName);
            return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
        }

        var configuredApiKey = brainOptions.Value.ApiKey;
        if (!string.IsNullOrWhiteSpace(configuredApiKey) && ConstantTimeEquals(token, configuredApiKey))
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, Guid.Empty.ToString()),
                new(ClaimTypes.Role, "Developer"),
                new("auth_method", "shared_api_key")
            };
            var identity = new ClaimsIdentity(claims, SchemeName);
            return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
        }

        return AuthenticateResult.Fail("Invalid API key or token.");
    }

    private static string? ExtractToken(HttpRequest request)
    {
        var authHeader = request.Headers.Authorization.ToString();
        if (!string.IsNullOrWhiteSpace(authHeader)
            && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return authHeader["Bearer ".Length..].Trim();
        }

        if (request.Headers.TryGetValue(ApiKeyHeaderName, out var apiKeyHeader))
            return apiKeyHeader.ToString().Trim();

        return null;
    }

    private static bool ConstantTimeEquals(string left, string right)
    {
        var leftBytes = Encoding.UTF8.GetBytes(left);
        var rightBytes = Encoding.UTF8.GetBytes(right);
        return leftBytes.Length == rightBytes.Length
               && CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }
}
