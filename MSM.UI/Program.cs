using System.Net;
using System.Security.Claims;
using System.Threading.RateLimiting;
using FluentValidation;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using MSM.BL.Abstract;
using MSM.BL.Concrete;
using MSM.BL.Options;
using MSM.BL.Validators;
using MSM.COMMON.Dtos;
using MSM.COMMON.Errors;
using MSM.DAL.Abstract;
using MSM.DAL.Concrete;
using MSM.DAL.Concrete.InMemory;
using MSM.UI.Concrete;
using MSM.UI.Hubs;
using MSM.UI.Middleware;
using MSM.UI.Security;

namespace MSM.UI;

public class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddSingleton(TimeProvider.System);
        var msmSection = builder.Configuration.GetSection(MsmOptions.SectionName);
        builder.Services.Configure<MsmOptions>(msmSection);
        var msmOptions = msmSection.Get<MsmOptions>() ?? new MsmOptions();
        msmOptions.ValidateForEnvironment(builder.Environment.IsProduction());

        builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection(SmtpOptions.SectionName));
        builder.Services.PostConfigure<SmtpOptions>(opts =>
        {
            if (builder.Environment.IsDevelopment() && !opts.IsConfigured)
            {
                opts.AllowDevPreviewCode = true;
            }
            else if (!builder.Environment.IsDevelopment())
            {
                opts.AllowDevPreviewCode = false;
            }
        });

        if (msmOptions.TrustForwardedHeaders)
        {
            builder.Services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                options.KnownIPNetworks.Clear();
                options.KnownProxies.Clear();

                if (msmOptions.KnownProxies is { Length: > 0 })
                {
                    foreach (var proxy in msmOptions.KnownProxies)
                    {
                        if (IPAddress.TryParse(proxy, out var ip))
                            options.KnownProxies.Add(ip);
                    }
                }
                else
                {
                    // Trust only loopback and RFC1918 private networks (e.g. local/Docker reverse proxies), not public internet IPs.
                    options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("127.0.0.0"), 8));
                    options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.IPv6Loopback, 128));
                    options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("10.0.0.0"), 8));
                    options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("172.16.0.0"), 12));
                    options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("192.168.0.0"), 16));
                }
            });
        }

        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

        builder.Services.AddControllers();
        builder.Services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "MyScrumMaster API";
                document.Info.Description =
                    "Create a personal access token (msm_pat_...) on the dashboard's Tokens page, click Authorize, and paste it. "
                    + "Calls made here change real data. Limits: 120 requests per minute, 20 for sign-in and password actions.";
                // Without a fixed address, clients use the one this document was loaded from, also behind an HTTPS proxy.
                document.Servers = null;

                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    Description = "A personal access token (msm_pat_...) or the access token from /api/auth/login."
                };
                document.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", document)] = [] }];
                return Task.CompletedTask;
            });
            options.AddSchemaTransformer((schema, context, _) =>
            {
                // Enums travel as numbers, so the description says what each one means.
                var type = context.JsonTypeInfo.Type;
                if (type.IsEnum)
                    schema.Description = string.Join(", ", Enum.GetValues(type).Cast<Enum>().Select(value => $"{value:D} = {value}"));
                return Task.CompletedTask;
            });
        });
        builder.Services.AddSignalR();

        var allowedOrigins = msmOptions.AllowedOrigins is { Length: > 0 }
            // Browsers send the origin without a trailing slash.
            ? msmOptions.AllowedOrigins.Select(origin => origin.Trim().TrimEnd('/')).ToArray()
            : builder.Environment.IsDevelopment()
                ? ["http://localhost:5173", "http://localhost:3000"]
                : [];

        builder.Services.AddCors(options =>
        {
            options.AddDefaultPolicy(policy =>
                policy.WithOrigins(allowedOrigins)
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .AllowCredentials());
        });

        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Too Many Requests",
                    Detail = "Too many requests. Please try again shortly.",
                    Instance = context.HttpContext.Request.Path
                };
                problem.Extensions["errorCode"] = ApiErrorCodes.RateLimited;
                problem.Extensions["correlationId"] = context.HttpContext.TraceIdentifier;

                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await context.HttpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
            };

            options.AddPolicy("msm-api", httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
                                  ?? httpContext.User.FindFirstValue(ClaimTypes.Email)
                                  ?? httpContext.Connection.RemoteIpAddress?.ToString()
                                  ?? "anonymous",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 120,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    }));

            options.AddPolicy("auth-strict", httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 20,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    }));
        });

        var postgresConnection = builder.Configuration.GetConnectionString("Postgres");
        if (!string.IsNullOrWhiteSpace(postgresConnection))
        {
            builder.Services.AddDbContext<MsmDbContext>(options =>
                options.UseNpgsql(postgresConnection, npgsql => npgsql.UseVector()));
            builder.Services.AddScoped<IDeveloperRepository, DeveloperRepository>();
            builder.Services.AddScoped<IPersonalAccessTokenRepository, PersonalAccessTokenRepository>();
            builder.Services.AddScoped<IPasswordResetRepository, PasswordResetRepository>();
            builder.Services.AddScoped<IProjectRepository, ProjectRepository>();
            builder.Services.AddScoped<IProjectPlanRepository, ProjectPlanRepository>();
            builder.Services.AddScoped<IRepositoryEventRepository, RepositoryEventRepository>();
            builder.Services.AddScoped<ITaskClaimRepository, TaskClaimRepository>();
        }
        else
        {
            builder.Services.AddSingleton<IDeveloperRepository, InMemoryDeveloperRepository>();
            builder.Services.AddSingleton<IPersonalAccessTokenRepository, InMemoryPersonalAccessTokenRepository>();
            builder.Services.AddSingleton<IPasswordResetRepository, InMemoryPasswordResetRepository>();
            builder.Services.AddSingleton<IProjectRepository, InMemoryProjectRepository>();
            builder.Services.AddSingleton<IProjectPlanRepository, InMemoryProjectPlanRepository>();
            builder.Services.AddSingleton<IRepositoryEventRepository, InMemoryRepositoryEventRepository>();
            builder.Services.AddSingleton<ITaskClaimRepository, InMemoryTaskClaimRepository>();
        }

        var redisConnection = builder.Configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redisConnection))
        {
            builder.Services.AddStackExchangeRedisCache(options => options.Configuration = redisConnection);
            builder.Services.AddSingleton<IActiveWorkStore, DistributedActiveWorkStore>();
        }
        else
        {
            builder.Services.AddSingleton<IActiveWorkStore, InMemoryActiveWorkStore>();
        }

        builder.Services.AddSingleton<ITeamNotificationPublisher, SignalRNotificationPublisher>();
        builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
        builder.Services.AddScoped<IAuthService, AuthService>();
        builder.Services.AddScoped<IAdminService, AdminService>();
        builder.Services.AddScoped<IProjectService, ProjectService>();
        builder.Services.AddScoped<IProjectPlanService, ProjectPlanService>();
        builder.Services.AddHttpClient<IAzureDevOpsSyncService, AzureDevOpsSyncService>(client =>
            {
                client.Timeout = TimeSpan.FromSeconds(15);
            })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
            {
                AllowAutoRedirect = false
            });
        builder.Services.AddScoped<IOverlapEngine, OverlapEngine>();
        builder.Services.AddScoped<IContextService, ContextService>();
        builder.Services.AddScoped<ITaskClaimService, TaskClaimService>();
        builder.Services.AddScoped<IAzureDevOpsWebhookService, AzureDevOpsWebhookService>();

        builder.Services.AddScoped<IValidator<DeveloperHeartbeatDto>, DeveloperHeartbeatValidator>();
        builder.Services.AddScoped<IValidator<TaskClaimRequestDto>, TaskClaimRequestValidator>();
        builder.Services.AddScoped<IValidator<OverlapCheckRequestDto>, OverlapCheckRequestValidator>();
        builder.Services.AddScoped<IValidator<ContextRequestDto>, ContextRequestValidator>();
        builder.Services.AddScoped<IValidator<RegisterRequestDto>, RegisterRequestValidator>();
        builder.Services.AddScoped<IValidator<LoginRequestDto>, LoginRequestValidator>();
        builder.Services.AddScoped<IValidator<CreatePatRequestDto>, CreatePatRequestValidator>();
        builder.Services.AddScoped<IValidator<VerifyTwoFactorLoginRequestDto>, VerifyTwoFactorLoginRequestValidator>();
        builder.Services.AddScoped<IValidator<EnableTwoFactorRequestDto>, EnableTwoFactorRequestValidator>();
        builder.Services.AddScoped<IValidator<DisableTwoFactorRequestDto>, DisableTwoFactorRequestValidator>();
        builder.Services.AddScoped<IValidator<RegenerateRecoveryCodesRequestDto>, RegenerateRecoveryCodesRequestValidator>();
        builder.Services.AddScoped<IValidator<ForgotPasswordRequestDto>, ForgotPasswordRequestValidator>();
        builder.Services.AddScoped<IValidator<ResetPasswordRequestDto>, ResetPasswordRequestValidator>();
        builder.Services.AddScoped<IValidator<ChangePasswordRequestDto>, ChangePasswordRequestValidator>();
        builder.Services.AddScoped<IValidator<UpdateProfileRequestDto>, UpdateProfileRequestValidator>();
        builder.Services.AddScoped<IValidator<CreateProjectRequestDto>, CreateProjectRequestValidator>();
        builder.Services.AddScoped<IValidator<AddProjectMemberRequestDto>, AddProjectMemberRequestValidator>();
        builder.Services.AddScoped<IValidator<JoinProjectByCodeRequestDto>, JoinProjectByCodeRequestValidator>();
        builder.Services.AddScoped<IValidator<CreatePlanItemRequestDto>, CreatePlanItemRequestValidator>();
        builder.Services.AddScoped<IValidator<UpdatePlanItemRequestDto>, UpdatePlanItemRequestValidator>();
        builder.Services.AddScoped<IValidator<ImportMarkdownPlanRequestDto>, ImportMarkdownPlanRequestValidator>();
        builder.Services.AddScoped<IValidator<AzureDevOpsConfigRequestDto>, AzureDevOpsConfigRequestValidator>();
        builder.Services.AddScoped<IValidator<UpdateUserRoleRequestDto>, UpdateUserRoleRequestValidator>();
        builder.Services.AddScoped<IValidator<CreateUserRequestDto>, CreateUserRequestValidator>();

        var signingKey = AuthService.GetSigningKey(msmOptions.JwtSigningKey);
        builder.Services.AddAuthentication(options =>
            {
                options.DefaultScheme = "MsmSmartAuth";
                options.DefaultChallengeScheme = "MsmSmartAuth";
            })
            .AddPolicyScheme("MsmSmartAuth", "JWT or PAT", options =>
            {
                options.ForwardDefaultSelector = context =>
                {
                    if (context.Request.Headers.ContainsKey(PersonalAccessTokenAuthHandler.ApiKeyHeaderName))
                        return PersonalAccessTokenAuthHandler.SchemeName;

                    var authHeader = context.Request.Headers.Authorization.ToString();
                    if (authHeader.StartsWith($"Bearer {AuthService.PatPrefix}", StringComparison.Ordinal))
                        return PersonalAccessTokenAuthHandler.SchemeName;

                    return JwtBearerDefaults.AuthenticationScheme;
                };
            })
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = signingKey,
                    ValidateIssuer = true,
                    ValidIssuer = msmOptions.JwtIssuer,
                    ValidateAudience = true,
                    ValidAudience = msmOptions.JwtAudience,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(1)
                };

                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        var path = context.HttpContext.Request.Path;
                        if (!string.IsNullOrEmpty(accessToken)
                            && path.StartsWithSegments("/hubs/team"))
                        {
                            context.Token = accessToken;
                        }
                        return Task.CompletedTask;
                    },
                    OnTokenValidated = async context =>
                    {
                        var purpose = context.Principal?.FindFirst(AuthService.TokenPurposeClaim)?.Value;
                        if (string.Equals(purpose, AuthService.TwoFactorChallengePurpose, StringComparison.Ordinal))
                        {
                            context.Fail("Two-factor challenge token cannot be used as an access token.");
                            return;
                        }

                        var sub = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                        if (!Guid.TryParse(sub, out var developerId))
                        {
                            context.Fail("Session has been revoked.");
                            return;
                        }

                        var developerRepository = context.HttpContext.RequestServices.GetRequiredService<IDeveloperRepository>();
                        var developer = await developerRepository.GetByIdAsync(developerId, context.HttpContext.RequestAborted);
                        if (developer is null
                            || developer.DisabledAtUtc.HasValue
                            || (developer.TokensValidAfterUtc.HasValue
                                && context.SecurityToken.ValidFrom < developer.TokensValidAfterUtc.Value.AddSeconds(-1)))
                        {
                            context.Fail("Session has been revoked.");
                            return;
                        }

                        // The role inside the token can be outdated; the database decides.
                        if (context.Principal?.Identity is ClaimsIdentity identity)
                        {
                            foreach (var claim in identity.FindAll(identity.RoleClaimType).ToList())
                                identity.RemoveClaim(claim);
                            identity.AddClaim(new Claim(identity.RoleClaimType, developer.Role));
                        }
                    }
                };
            })
            .AddScheme<AuthenticationSchemeOptions, PersonalAccessTokenAuthHandler>(
                PersonalAccessTokenAuthHandler.SchemeName,
                null);

        builder.Services.AddAuthorizationBuilder()
            .AddPolicy("AuthenticatedUser", policy => policy.RequireAuthenticatedUser())
            .AddPolicy("AdminOnly", policy => policy.RequireRole("Admin"))
            .AddPolicy("MsmAccess", policy =>
            {
                if (msmOptions.RequireAuth)
                    policy.RequireAuthenticatedUser();
                else
                    policy.RequireAssertion(_ => true);
            });

        var app = builder.Build();

        using (var scope = app.Services.CreateScope())
        {
            if (!string.IsNullOrWhiteSpace(postgresConnection) && msmOptions.AutoMigrate)
            {
                app.Logger.LogInformation("Applying pending PostgreSQL EF Core migrations...");
                var dbContext = scope.ServiceProvider.GetRequiredService<MsmDbContext>();
                await dbContext.Database.MigrateAsync();
                app.Logger.LogInformation("PostgreSQL EF Core migrations applied successfully.");
            }

            if (msmOptions.SeedDefaultAdmin && !string.IsNullOrWhiteSpace(msmOptions.DefaultAdminPassword))
            {
                var authService = scope.ServiceProvider.GetRequiredService<IAuthService>();
                await authService.EnsureDefaultAdminAsync();

                // Sample data is only for local development.
                if (app.Environment.IsDevelopment())
                {
                    var projectService = scope.ServiceProvider.GetRequiredService<IProjectService>();
                    await projectService.EnsureDefaultProjectForAdminAsync();

                    var planService = scope.ServiceProvider.GetRequiredService<IProjectPlanService>();
                    await planService.EnsureDefaultPlanItemsAsync(ProjectService.DefaultProjectId, "MyScrumMasterApi");
                }
            }
        }

        if (string.IsNullOrWhiteSpace(postgresConnection) || string.IsNullOrWhiteSpace(redisConnection))
        {
            app.Logger.LogInformation(
                "MSM running with fallback mode (Storage: {Storage}, Cache: {Cache}, RequireAuth: {RequireAuth}).",
                string.IsNullOrWhiteSpace(postgresConnection) ? "InMemory" : "PostgreSQL",
                string.IsNullOrWhiteSpace(redisConnection) ? "InMemory" : "Redis",
                msmOptions.RequireAuth);
        }

        if (msmOptions.TrustForwardedHeaders)
        {
            app.UseForwardedHeaders();
        }

        app.Use(async (context, next) =>
        {
            context.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
            context.Response.Headers.TryAdd("X-Frame-Options", "DENY");
            context.Response.Headers.TryAdd("Referrer-Policy", "no-referrer");
            context.Response.Headers.TryAdd("Permissions-Policy", "camera=(), microphone=(), geolocation=()");
            await next();
        });

        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseExceptionHandler();

        app.MapOpenApi();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/openapi/v1.json", "MyScrumMaster API");
            options.DocumentTitle = "MyScrumMaster API";
        });

        if (!app.Environment.IsDevelopment() && msmOptions.ForceHttpsRedirection)
        {
            app.UseHttpsRedirection();
        }

        var websiteUrl = msmOptions.WebsiteUrl?.Trim().TrimEnd('/');
        var servesWebsite = string.IsNullOrEmpty(websiteUrl);
        if (servesWebsite)
        {
            app.UseDefaultFiles();
            app.UseStaticFiles();
        }

        app.UseCors();
        app.UseMiddleware<WebhookAuthMiddleware>();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();

        app.MapControllers();
        app.MapHub<TeamHub>("/hubs/team");
        app.MapFallback("/api/{**path}", () => Results.Problem(statusCode: StatusCodes.Status404NotFound));

        var webRoot = app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
        if (!servesWebsite)
        {
            app.MapFallback((HttpRequest request) => Results.Redirect($"{websiteUrl}{request.Path.ToUriComponent()}{request.QueryString}"));
        }
        else if (File.Exists(Path.Combine(webRoot, "index.html")))
        {
            app.MapFallbackToFile("index.html");
        }

        await app.RunAsync();
    }
}
