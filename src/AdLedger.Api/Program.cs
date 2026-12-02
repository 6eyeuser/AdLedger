using System.Security.Cryptography;
using System.Threading.RateLimiting;
using AdLedger.Api.Auth;
using AdLedger.Api.Health;
using AdLedger.Api.Middleware;
using AdLedger.Api.Reports;
using AdLedger.Core.Ingestion;
using AdLedger.Data;
using AdLedger.Data.Ingestion;
using AdLedger.Data.Reports;
using AdLedger.Data.Repositories;
using AdLedger.Data.Sql;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Serilog;
using Serilog.Formatting.Compact;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

EnvFile.LoadFrom(AppContext.BaseDirectory);

builder.Logging.ClearProviders();

builder.Host.UseSerilog((context, _, logger) => logger
    .ReadFrom.Configuration(context.Configuration)
    .MinimumLevel.Information()
    .Enrich.FromLogContext()
    .Enrich.WithProperty("service", "AdLedger.Api")
    .WriteTo.Console(new CompactJsonFormatter())
    .WriteTo.File(
        new CompactJsonFormatter(),
        Path.Combine("logs", "api-.json"),
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 7,
        shared: true),
    preserveStaticLogger: true,
    writeToProviders: true);

var rawConnection = builder.Configuration.GetConnectionString("App")
    ?? "Server=localhost,1433;Database=AdLedger;User Id=adledger_app;TrustServerCertificate=true;Encrypt=false";

var connectionBuilder = new SqlConnectionStringBuilder(rawConnection);
if (string.IsNullOrEmpty(connectionBuilder.Password))
{
    connectionBuilder.Password = Environment.GetEnvironmentVariable("SQL_APP_PASSWORD") ?? string.Empty;
}

if (string.IsNullOrEmpty(connectionBuilder.Password))
{
    throw new InvalidOperationException(
        "No database password. Set SQL_APP_PASSWORD (see .env.example) or ConnectionStrings:App.");
}

var appConnectionString = connectionBuilder.ConnectionString;

var configuredKey = builder.Configuration["Jwt:SigningKey"]
    ?? Environment.GetEnvironmentVariable("JWT_SIGNING_KEY");
byte[] signingKey;
if (string.IsNullOrWhiteSpace(configuredKey))
{
    if (!builder.Environment.IsDevelopment())
    {
        throw new InvalidOperationException("Jwt:SigningKey is required outside development.");
    }

    signingKey = RandomNumberGenerator.GetBytes(48);
    Log.Warning("ephemeral_signing_key development tokens will not survive a restart");
}
else
{
    signingKey = TokenService.KeyFrom(configuredKey);
}

var issuer = builder.Configuration["Jwt:Issuer"] ?? "adledger";

builder.Services.AddSingleton<ISqlConnectionFactory>(new SqlConnectionFactory(appConnectionString));
builder.Services.AddSingleton<ITenantConnectionFactory>(new TenantConnectionFactory(appConnectionString));
builder.Services.AddScoped<UserRepository>();
builder.Services.AddScoped<TenantRepository>();
builder.Services.AddScoped<CampaignRepository>();
builder.Services.AddScoped<IngestionRepository>();
builder.Services.AddScoped<IngestionRunner>();
builder.Services.AddScoped<ReportRepository>();
builder.Services.AddScoped<GroqAssistantClient>();
builder.Services.AddScoped<AssistantSqlExecutor>();

var redisConnection = builder.Configuration.GetConnectionString("Redis")
    ?? Environment.GetEnvironmentVariable("REDIS_CONNECTION");
if (!string.IsNullOrWhiteSpace(redisConnection))
{
    var redisOptions = ConfigurationOptions.Parse(redisConnection);
    redisOptions.AbortOnConnectFail = false;
    builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisOptions));
}

builder.Services.AddSingleton(sp => new ReportCache(
    sp.GetService<IConnectionMultiplexer>(),
    sp.GetRequiredService<IMemoryCache>(),
    sp.GetRequiredService<ILogger<ReportCache>>()));

builder.Services.AddSingleton<IPublisherFeed, UnavailablePublisherFeed>();
builder.Services.AddSingleton(new TokenService(signingKey, issuer));
builder.Services.AddHttpClient();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<LoginThrottle>();
builder.Services.AddProblemDetails();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options => options.SwaggerDoc("v1", new OpenApiInfo
{
    Title = "AdNexus API",
    Version = "1.0.0",
    Description = "Multi-tenant ad performance analytics API.",
}));

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = issuer,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(signingKey),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "email",
            RoleClaimType = "role",
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (context.Request.Cookies.TryGetValue(TokenService.CookieName, out var token))
                {
                    context.Token = token;
                }

                return Task.CompletedTask;
            },
            OnChallenge = async context =>
            {
                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/problem+json";
                context.Response.Headers.CacheControl = "no-store";
                await context.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Type = "https://httpstatuses.io/401",
                    Title = "Not signed in",
                    Status = StatusCodes.Status401Unauthorized,
                    Detail = "Sign in to continue.",
                    Extensions = { ["traceId"] = context.HttpContext.TraceIdentifier },
                });
            },
            OnForbidden = async context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/problem+json";
                await context.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Type = "https://httpstatuses.io/403",
                    Title = "Not allowed",
                    Status = StatusCodes.Status403Forbidden,
                    Detail = "Your role does not allow this action.",
                    Extensions = { ["traceId"] = context.HttpContext.TraceIdentifier },
                });
            },
        };
    });

builder.Services.AddAuthorization(options => options.AddRolePolicies());

var loginPerMinute = builder.Configuration.GetValue("RateLimits:LoginPerMinute", 5);

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = loginPerMinute,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        }));

    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
    {
        var partition = context.User.Identity?.IsAuthenticated == true
            ? $"user:{context.User.FindFirst("email")?.Value}"
            : $"ip:{context.Connection.RemoteIpAddress}";

        return RateLimitPartition.GetFixedWindowLimiter(partition, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 100,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        });
    });
});

builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseSerilogRequestLogging();
app.UseMiddleware<RequestedWithMiddleware>();
app.UseRateLimiter();

app.UseExceptionHandler(handler => handler.Run(async context =>
{
    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    context.Response.ContentType = "application/problem+json";
    await context.Response.WriteAsJsonAsync(new ProblemDetails
    {
        Type = "https://httpstatuses.io/500",
        Title = "Unexpected error",
        Status = StatusCodes.Status500InternalServerError,
        Detail = "The request failed. Quote the traceId when reporting it.",
        Extensions = { ["traceId"] = context.TraceIdentifier },
    });
}));

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false,
});
app.MapHealthChecks("/health/ready");

app.Run();

public partial class Program;

