// <copyright file="AdminProvisioningEndpointsTests.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using System.Security.Claims;
using LocalService.Api.Admin;
using LocalService.Domain.Identity;
using LocalService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LocalService.Tests;

public sealed class AdminProvisioningEndpointsTests
{
    [Fact]
    public async Task ProvisionAsync_CreatesAdminOnlyUserWithHashedPassword()
    {
        await using var context = CreateIdentityContext();
        var result = await AdminProvisioningEndpoints.ProvisionAsync(
            Request(),
            context.UserManager,
            context.RoleManager,
            context.DbContext,
            CancellationToken.None);

        var created = Assert.IsType<Created<AdminProvisionResponse>>(result.Result);
        Assert.Equal("Sreeparvathy", created.Value!.FullName);
        Assert.Equal(["Admin"], created.Value.Roles);

        var user = await context.UserManager.FindByEmailAsync(
            "sreeparvathy@example.com");
        Assert.NotNull(user);
        Assert.NotEqual("VivaDemo!2026", user!.PasswordHash);
        Assert.True(await context.UserManager.CheckPasswordAsync(
            user,
            "VivaDemo!2026"));
        Assert.Equal(["Admin"], await context.UserManager.GetRolesAsync(user));
        Assert.Equal(
            "Sreeparvathy",
            (await context.UserManager.GetClaimsAsync(user))
                .Single(claim => claim.Type == ClaimTypes.Name).Value);
    }

    [Fact]
    public async Task ProvisionAsync_ReturnsConflictForDuplicateNormalizedEmail()
    {
        await using var context = CreateIdentityContext();
        var first = await AdminProvisioningEndpoints.ProvisionAsync(
            Request(),
            context.UserManager,
            context.RoleManager,
            context.DbContext,
            CancellationToken.None);
        Assert.IsType<Created<AdminProvisionResponse>>(first.Result);

        var duplicate = await AdminProvisioningEndpoints.ProvisionAsync(
            Request() with { Email = "SREEPARVATHY@EXAMPLE.COM" },
            context.UserManager,
            context.RoleManager,
            context.DbContext,
            CancellationToken.None);

        Assert.IsType<Conflict>(duplicate.Result);
        Assert.Equal(
            1,
            context.DbContext.Users.Count(user =>
                user.NormalizedEmail == "SREEPARVATHY@EXAMPLE.COM"));
    }

    [Fact]
    public async Task ProvisionAsync_RejectsInvalidPasswordWithoutCreatingUser()
    {
        await using var context = CreateIdentityContext();

        var result = await AdminProvisioningEndpoints.ProvisionAsync(
            Request() with { Password = "short" },
            context.UserManager,
            context.RoleManager,
            context.DbContext,
            CancellationToken.None);

        var badRequest = Assert.IsType<
            BadRequest<IReadOnlyDictionary<string, string[]>>>(result.Result);
        Assert.Contains("Password", badRequest.Value!.Keys);
        Assert.Null(await context.UserManager.FindByEmailAsync(
            "sreeparvathy@example.com"));
    }

    [Fact]
    public async Task ProvisionEndpoint_RequiresAdminRole()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ContentRootPath = Path.GetTempPath(),
            EnvironmentName = "Development",
        });
        builder.Services.AddAuthorization();
        builder.Services.AddDbContext<AppDbContext>(options =>
            options.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        builder.Services
            .AddIdentity<ApplicationUser, IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>();
        var app = builder.Build();
        app.MapAdminProvisioning();

        var endpoint = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(item => item.RoutePattern.RawText == "/api/admin/provision");
        var policy = endpoint.Metadata.GetMetadata<AuthorizationPolicy>()!;
        var authorization = app.Services
            .GetRequiredService<IAuthorizationService>();

        var customer = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Role, "Customer")],
            "Test"));
        var admin = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Role, "Admin")],
            "Test"));

        Assert.False((await authorization.AuthorizeAsync(
            customer,
            resource: null,
            policy)).Succeeded);
        Assert.True((await authorization.AuthorizeAsync(
            admin,
            resource: null,
            policy)).Succeeded);
    }

    private static AdminProvisionRequest Request() =>
        new(
            "Sreeparvathy",
            "sreeparvathy@example.com",
            "VivaDemo!2026");

    private static IdentityTestContext CreateIdentityContext()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options =>
            options
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .ConfigureWarnings(warnings =>
                    warnings.Ignore(
                        InMemoryEventId.TransactionIgnoredWarning)));
        services
            .AddIdentity<ApplicationUser, IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>();

        var provider = services.BuildServiceProvider();
        var scope = provider.CreateScope();
        var roleManager = scope.ServiceProvider
            .GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        roleManager.CreateAsync(new IdentityRole<Guid>("Admin")).GetAwaiter().GetResult();

        return new IdentityTestContext(
            provider,
            scope,
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
            roleManager);
    }

    private sealed class IdentityTestContext(
        ServiceProvider provider,
        IServiceScope scope,
        AppDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole<Guid>> roleManager) : IAsyncDisposable
    {
        public AppDbContext DbContext { get; } = dbContext;
        public UserManager<ApplicationUser> UserManager { get; } = userManager;
        public RoleManager<IdentityRole<Guid>> RoleManager { get; } = roleManager;

        public async ValueTask DisposeAsync()
        {
            scope.Dispose();
            await provider.DisposeAsync();
        }
    }
}
