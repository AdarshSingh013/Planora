using System.Diagnostics;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using TaskFlow.Api.Background;
using TaskFlow.Api.Data;
using TaskFlow.Api.Entities;
using TaskFlow.Api.Middleware;
using TaskFlow.Api.Services;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

    // Render injects PORT dynamically for Docker web services; locally defaults to ASPNETCORE_URLS (8080).
    var renderPort = Environment.GetEnvironmentVariable("PORT");
    if (int.TryParse(renderPort, out var parsedPort) && parsedPort > 0)
    {
        builder.WebHost.UseUrls($"http://+:{parsedPort}");
    }

    builder.Host.UseSerilog((context, services, configuration) => configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext());

    builder.Services.AddSingleton(TimeProvider.System);
    builder.Services.AddHttpContextAccessor();

    builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
    builder.Services.Configure<AdminSeedOptions>(builder.Configuration.GetSection(AdminSeedOptions.SectionName));

    builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
    builder.Services.AddScoped<ICurrentUser, CurrentUser>();
    builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
    builder.Services.AddScoped<IAuthService, AuthService>();
    builder.Services.AddScoped<IUserService, UserService>();
    builder.Services.AddScoped<IProjectAccessService, ProjectAccessService>();
    builder.Services.AddScoped<IProjectService, ProjectService>();
    builder.Services.AddScoped<ITaskService, TaskService>();
    builder.Services.AddScoped<ICommentService, CommentService>();
    builder.Services.AddScoped<IDashboardService, DashboardService>();
    builder.Services.AddScoped<INotificationService, NotificationService>();
    builder.Services.AddScoped<IDeadlineReminderProcessor, DeadlineReminderProcessor>();
    builder.Services.AddHostedService<DeadlineReminderService>();

    builder.Services.AddControllers();
    builder.Services.AddOpenApi();

    builder.Services.AddProblemDetails(options =>
    {
        options.CustomizeProblemDetails = context =>
        {
            context.ProblemDetails.Extensions["traceId"] ??=
                Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
        };
    });
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

    var rawConnectionString =
        builder.Configuration.GetConnectionString("DefaultConnection")
        ?? builder.Configuration["DB_CONNECTION_STRING"]
        ?? builder.Configuration["DATABASE_URL"]
        ?? string.Empty;

    var connectionString = PostgresConnectionStringHelper.Normalize(rawConnectionString);

    builder.Services.AddDbContext<TaskFlowDbContext>(options =>
        options.UseNpgsql(connectionString));

    builder.Services.AddHealthChecks()
        .AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);

    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer();

    builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
        .Configure<IConfiguration>((options, configuration) =>
        {
            var jwtSection = configuration.GetSection(JwtOptions.SectionName);
            var key = jwtSection["Key"] ?? string.Empty;
            var issuer = jwtSection["Issuer"] ?? "TaskFlow.Api";
            var audience = jwtSection["Audience"] ?? "TaskFlow.Web";

            SecurityKey? signingKey = Encoding.UTF8.GetByteCount(key) >= 32
                ? new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key))
                : null;

            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = issuer,
                ValidateAudience = true,
                ValidAudience = audience,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = signingKey,
                ClockSkew = TimeSpan.FromSeconds(30)
            };

            options.Events = new JwtBearerEvents
            {
                OnTokenValidated = async context =>
                {
                    var rawUserId = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                    if (!int.TryParse(rawUserId, out var userId))
                    {
                        context.Fail("Invalid user identifier claim.");
                        return;
                    }

                    var db = context.HttpContext.RequestServices.GetRequiredService<TaskFlowDbContext>();
                    var userState = await db.Users
                        .AsNoTracking()
                        .Where(u => u.Id == userId)
                        .Select(u => new { u.IsActive, u.Role, u.Email, u.FullName })
                        .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

                    if (userState is null || !userState.IsActive)
                    {
                        var logger = context.HttpContext.RequestServices
                            .GetRequiredService<ILoggerFactory>()
                            .CreateLogger("JwtAuth");
                        logger.LogWarning("Rejected token for missing or deactivated UserId {UserId}.", userId);
                        context.Fail("User account is inactive or no longer exists.");
                        return;
                    }

                    if (context.Principal?.Identity is ClaimsIdentity identity)
                    {
                        foreach (var claim in identity.FindAll(ClaimTypes.Role).ToList())
                        {
                            identity.RemoveClaim(claim);
                        }
                        foreach (var claim in identity.FindAll(ClaimTypes.Email).ToList())
                        {
                            identity.RemoveClaim(claim);
                        }
                        foreach (var claim in identity.FindAll(ClaimTypes.Name).ToList())
                        {
                            identity.RemoveClaim(claim);
                        }

                        identity.AddClaim(new Claim(ClaimTypes.Role, userState.Role.ToString()));
                        identity.AddClaim(new Claim(ClaimTypes.Email, userState.Email));
                        identity.AddClaim(new Claim(ClaimTypes.Name, userState.FullName));
                    }
                },
                OnChallenge = async context =>
                {
                    context.HandleResponse();
                    await WriteAuthProblemDetailsAsync(
                        context.HttpContext,
                        StatusCodes.Status401Unauthorized,
                        "Unauthorized",
                        "Authentication is required to access this resource.");
                },
                OnForbidden = async context =>
                {
                    var logger = context.HttpContext.RequestServices
                        .GetRequiredService<ILoggerFactory>()
                        .CreateLogger("JwtAuth");
                    logger.LogWarning(
                        "Authorization forbidden for {Method} {Path}.",
                        context.HttpContext.Request.Method,
                        context.HttpContext.Request.Path);

                    await WriteAuthProblemDetailsAsync(
                        context.HttpContext,
                        StatusCodes.Status403Forbidden,
                        "Forbidden",
                        "You do not have permission to perform this action.");
                }
            };
        });

    builder.Services.AddAuthorizationBuilder()
        .AddPolicy(AuthPolicies.AdminOnly, policy =>
            policy.RequireRole(nameof(UserRole.Admin)))
        .AddPolicy(AuthPolicies.ProjectManagerOrAdmin, policy =>
            policy.RequireRole(nameof(UserRole.Admin), nameof(UserRole.ProjectManager)))
        .AddPolicy(AuthPolicies.AuthenticatedUser, policy =>
            policy.RequireRole(AuthPolicies.AllRoles));

    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.OnRejected = async (context, cancellationToken) =>
        {
            await WriteAuthProblemDetailsAsync(
                context.HttpContext,
                StatusCodes.Status429TooManyRequests,
                "Too many requests",
                "Too many authentication attempts. Please try again later.",
                cancellationToken);
        };

        options.AddPolicy("auth", httpContext =>
        {
            var configuration = httpContext.RequestServices.GetRequiredService<IConfiguration>();
            var authPermitLimit = configuration.GetValue("RateLimiting:AuthPermitLimit", 10);
            var authWindowSeconds = configuration.GetValue("RateLimiting:AuthWindowSeconds", 60);
            var clientKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

            return RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: clientKey,
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = authPermitLimit,
                    Window = TimeSpan.FromSeconds(authWindowSeconds),
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    QueueLimit = 0
                });
        });
    });

    var allowedOrigins = builder.Configuration
        .GetSection("Cors:AllowedOrigins")
        .Get<string[]>() ?? ["http://localhost:4200"];

    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("10.0.0.0"), 8));
        options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("172.16.0.0"), 12));
        options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("192.168.0.0"), 16));
    });

    builder.Services.AddCors(options =>
    {
        options.AddPolicy("AngularDev", policy =>
        {
            policy.WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod();
        });
    });

    var app = builder.Build();

    if (app.Environment.IsProduction() && !EF.IsDesignTime)
    {
        var configuredJwtKey = app.Configuration["Jwt:Key"] ?? string.Empty;
        if (Encoding.UTF8.GetByteCount(configuredJwtKey) < 32)
        {
            throw new InvalidOperationException("Jwt:Key must be configured with at least 32 bytes in Production.");
        }
    }

    if (!EF.IsDesignTime)
    {
        await DatabaseSeeder.InitializeAsync(app.Services);
    }

    app.UseForwardedHeaders();

    app.Use(async (context, next) =>
    {
        context.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
        context.Response.Headers.TryAdd("X-Frame-Options", "DENY");
        context.Response.Headers.TryAdd("Referrer-Policy", "no-referrer");
        await next();
    });

    app.UseSerilogRequestLogging(options =>
    {
        options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
        {
            diagnosticContext.Set("TraceId", httpContext.TraceIdentifier);
        };
    });

    app.UseExceptionHandler();

    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/openapi/v1.json", "TaskFlow API v1");
        });
    }

    app.UseCors("AngularDev");
    app.UseRateLimiter();
    app.UseAuthentication();
    app.UseAuthorization();

    app.MapControllers();
    app.MapHealthChecks("/health", new HealthCheckOptions
    {
        ResponseWriter = WriteHealthReportAsync
    });

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "TaskFlow.Api terminated unexpectedly");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

static Task WriteHealthReportAsync(HttpContext context, HealthReport report)
{
    context.Response.ContentType = "application/json; charset=utf-8";

    var payload = new
    {
        status = report.Status.ToString(),
        totalDurationMs = Math.Round(report.TotalDuration.TotalMilliseconds, 2),
        checks = report.Entries.ToDictionary(
            entry => entry.Key,
            entry => new
            {
                status = entry.Value.Status.ToString(),
                description = entry.Value.Description,
                durationMs = Math.Round(entry.Value.Duration.TotalMilliseconds, 2)
            })
    };

    return context.Response.WriteAsync(JsonSerializer.Serialize(payload));
}

static async Task WriteAuthProblemDetailsAsync(
    HttpContext context,
    int statusCode,
    string title,
    string detail,
    CancellationToken cancellationToken = default)
{
    if (context.Response.HasStarted)
    {
        return;
    }

    context.Response.StatusCode = statusCode;

    var problemDetailsService = context.RequestServices.GetRequiredService<IProblemDetailsService>();
    var problemDetails = new ProblemDetails
    {
        Status = statusCode,
        Title = title,
        Detail = detail
    };
    problemDetails.Extensions["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier;

    await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
    {
        HttpContext = context,
        ProblemDetails = problemDetails
    });
}

public partial class Program;
