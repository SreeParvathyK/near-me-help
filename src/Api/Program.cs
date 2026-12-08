// <copyright file="Program.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Infrastructure;
using LocalService.Infrastructure.Persistence;
using LocalService.Api.Auth;
using LocalService.Api.Bookings;
using LocalService.Api.Providers;
using LocalService.Api.ServiceRequests;
using LocalService.Api.Admin;
using LocalService.Api.Notifications;
using LocalService.Api.Reviews;
using LocalService.Api.AI;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddInfrastructure(builder.Configuration);

var jwtSection = builder.Configuration.GetSection("Jwt");
var issuer = jwtSection["Issuer"];
var audience = jwtSection["Audience"];
var signingKey = jwtSection["SigningKey"];
var accessTokenLifetimeMinutes = jwtSection.GetValue<int?>("AccessTokenLifetimeMinutes");

if (string.IsNullOrWhiteSpace(issuer))
{
    throw new InvalidOperationException("Jwt:Issuer is required.");
}

if (string.IsNullOrWhiteSpace(audience))
{
    throw new InvalidOperationException("Jwt:Audience is required.");
}

if (string.IsNullOrWhiteSpace(signingKey))
{
    throw new InvalidOperationException(
        "Jwt:SigningKey is required. Configure it in the API project's User Secrets.");
}

if (accessTokenLifetimeMinutes is not 30)
{
    throw new InvalidOperationException(
        "Jwt:AccessTokenLifetimeMinutes must be 30.");
}

byte[] signingKeyBytes;
try
{
    signingKeyBytes = Convert.FromBase64String(signingKey);
}
catch (FormatException)
{
    throw new InvalidOperationException(
        "Jwt:SigningKey must be a valid Base64-encoded key.");
}

if (signingKeyBytes.Length < 32)
{
    throw new InvalidOperationException(
        "Jwt:SigningKey must decode to at least 32 bytes.");
}

var symmetricSigningKey = new SymmetricSecurityKey(signingKeyBytes);
builder.Services.AddSingleton(symmetricSigningKey);

builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.SaveToken = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = symmetricSigningKey,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddHttpClient<IRequestUnderstandingClient, RequestUnderstandingClient>(
    (serviceProvider, client) =>
    {
        var configuration = serviceProvider.GetRequiredService<IConfiguration>();
        var baseUrl = configuration["AI:RequestUnderstanding:BaseUrl"]
            ?? "http://127.0.0.1:8001/";
        var timeoutSeconds = configuration.GetValue<int?>(
            "AI:RequestUnderstanding:TimeoutSeconds") ?? 60;

        client.BaseAddress = new Uri(
            baseUrl.TrimEnd('/') + "/",
            UriKind.Absolute);
        client.Timeout = TimeSpan.FromSeconds(
            timeoutSeconds > 0 ? timeoutSeconds : 60);
    });

var app = builder.Build();

await SeedApplicationRolesAsync(app);

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapAdminProvisioning();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealth();
app.MapCustomerRegistration();
app.MapProviderRegistration();
app.MapLogin();
app.MapProviderProfile();
app.MapProviderServices();
app.MapProviderServiceAreas();
app.MapProviderAvailability();
app.MapServiceRequests();
app.MapAdminProviderVerification();
app.MapProviderVerification();
app.MapBookings();
app.MapProviderDiscovery();
app.MapReviews();
app.MapNotifications();
app.MapRequestUnderstanding();

app.Run();

static async Task SeedApplicationRolesAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var roleManager =
        scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();

    string[] roleNames =
    [
        "Customer",
        "Provider",
        "Admin",
    ];

    foreach (var roleName in roleNames)
    {
        if (await roleManager.RoleExistsAsync(roleName))
        {
            continue;
        }

        var result = await roleManager.CreateAsync(new IdentityRole<Guid>(roleName));
        if (!result.Succeeded)
        {
            var errors = string.Join("; ",
                result.Errors.Select(error => error.Description));

            throw new InvalidOperationException(
                $"Application startup failed because role '{roleName}' could not be created: {errors}");
        }
    }
}

static class HealthEndpoints
{
    public static void MapHealth(this WebApplication app)
    {
        app.MapGet("/api/health", (CancellationToken _) =>
                TypedResults.Ok(new HealthResponse("running")))
            .WithName("GetHealth")
            .WithSummary("Check whether the API is running")
            .WithDescription("Returns the API process status.");

        app.MapGet("/api/health/database", CheckDatabaseAsync)
            .WithName("GetDatabaseHealth")
            .WithSummary("Check database connectivity")
            .WithDescription("Reports whether the configured PostgreSQL database is reachable.")
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
    }

    private static async Task<Results<Ok<HealthResponse>, ProblemHttpResult>> CheckDatabaseAsync(
        AppDbContext dbContext,
        IConfiguration configuration,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("DatabaseHealth");
        if (string.IsNullOrWhiteSpace(configuration.GetConnectionString("NeonPooled")))
        {
            logger.LogWarning("Database health check failed: NeonPooled is not configured.");
            return TypedResults.Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Database unavailable");
        }

        try
        {
            if (await dbContext.Database.CanConnectAsync(cancellationToken))
            {
                return TypedResults.Ok(new HealthResponse("connected"));
            }
        }
        catch (ArgumentException)
        {
            logger.LogWarning("Database health check failed: invalid database configuration.");
            return TypedResults.Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Database unavailable");
        }
        catch (InvalidOperationException)
        {
            logger.LogWarning("Database health check failed: invalid database configuration.");
            return TypedResults.Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Database unavailable");
        }

        logger.LogWarning("Database health check failed: database is unavailable.");
        return TypedResults.Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
            title: "Database unavailable");
    }
}

/// <summary>Reports the API process status.</summary>
sealed record HealthResponse(string Status);
