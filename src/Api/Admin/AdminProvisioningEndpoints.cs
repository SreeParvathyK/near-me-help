// <copyright file="AdminProvisioningEndpoints.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using System.Net.Mail;
using System.Security.Claims;
using LocalService.Domain.Identity;
using LocalService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

namespace LocalService.Api.Admin;

internal sealed record AdminProvisionRequest(
    string? FullName,
    string? Email,
    string? Password);

internal sealed record AdminProvisionResponse(
    Guid Id,
    string FullName,
    string Email,
    IReadOnlyList<string> Roles);

internal static class AdminProvisioningEndpoints
{
    public static void MapAdminProvisioning(this WebApplication app)
    {
        app.MapPost("/api/admin/provision", ProvisionAsync)
            .RequireAuthorization(policy => policy.RequireRole("Admin"))
            .WithName("ProvisionAdmin")
            .WithSummary("Provision an Admin account for local development")
            .WithDescription(
                "Creates an Admin-only account using ASP.NET Identity. Registered in Development only.")
            .Produces<AdminProvisionResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status500InternalServerError);
    }

    internal static async Task<Results<
        Created<AdminProvisionResponse>,
        BadRequest<IReadOnlyDictionary<string, string[]>>,
        Conflict,
        ProblemHttpResult>> ProvisionAsync(
        AdminProvisionRequest request,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole<Guid>> roleManager,
        AppDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var fullName = request.FullName?.Trim();
        var email = request.Email?.Trim();
        var password = request.Password;
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (string.IsNullOrWhiteSpace(fullName))
        {
            errors["FullName"] = ["FullName is required."];
        }
        else if (fullName.Length > 100)
        {
            errors["FullName"] = ["FullName must be 100 characters or fewer."];
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            errors["Email"] = ["Email is required."];
        }
        else
        {
            try
            {
                var parsedEmail = new MailAddress(email);
                if (!string.Equals(
                    parsedEmail.Address,
                    email,
                    StringComparison.OrdinalIgnoreCase))
                {
                    throw new FormatException();
                }
            }
            catch (FormatException)
            {
                errors["Email"] = ["Email must be a valid email address."];
            }

            if (email.Length > 256)
            {
                errors["Email"] = ["Email must be 256 characters or fewer."];
            }
        }

        if (string.IsNullOrEmpty(password))
        {
            errors["Password"] = ["Password is required."];
        }
        else if (password.Length > 128)
        {
            errors["Password"] = ["Password must be 128 characters or fewer."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(errors);
        }

        var normalizedFullName = fullName!;
        var normalizedEmail = email!;
        var existingUser = await userManager.FindByEmailAsync(normalizedEmail);
        if (existingUser is not null)
        {
            return TypedResults.Conflict();
        }

        await using var transaction = await dbContext.Database
            .BeginTransactionAsync(cancellationToken);
        try
        {
            existingUser = await userManager.FindByEmailAsync(normalizedEmail);
            if (existingUser is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.Conflict();
            }

            var user = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = normalizedEmail,
                Email = normalizedEmail,
                EmailConfirmed = false,
            };

            var createResult = await userManager.CreateAsync(user, password!);
            if (!createResult.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);
                if (createResult.Errors.Any(error =>
                    error.Code.Contains("Duplicate", StringComparison.OrdinalIgnoreCase)))
                {
                    return TypedResults.Conflict();
                }

                var identityErrors = createResult.Errors
                    .GroupBy(error =>
                        error.Code.StartsWith(
                            "Password",
                            StringComparison.OrdinalIgnoreCase)
                            ? "Password"
                            : "Email")
                    .ToDictionary(
                        group => group.Key,
                        group => group.Select(error => error.Description).ToArray());
                return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(
                    identityErrors);
            }

            var nameClaimResult = await userManager.AddClaimAsync(
                user,
                new Claim(ClaimTypes.Name, normalizedFullName));
            if (!nameClaimResult.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Admin provisioning failed");
            }

            if (!await roleManager.RoleExistsAsync("Admin"))
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Admin role is unavailable");
            }

            var roleResult = await userManager.AddToRoleAsync(user, "Admin");
            if (!roleResult.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Admin provisioning failed");
            }

            await transaction.CommitAsync(cancellationToken);
            return TypedResults.Created(
                (string?)null,
                new AdminProvisionResponse(
                    user.Id,
                    normalizedFullName,
                    normalizedEmail,
                    ["Admin"]));
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }
}
