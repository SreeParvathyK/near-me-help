// <copyright file="CustomerRegistrationEndpoints.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using System.Net.Mail;
using System.Security.Claims;
using LocalService.Domain.Identity;
using LocalService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

namespace LocalService.Api.Auth;

internal sealed record CustomerRegistrationRequest(
    string FullName,
    string Email,
    string Password);

/// <summary>Safe details and access token returned after customer registration.</summary>
internal sealed record CustomerRegistrationResponse(
    Guid Id,
    string FullName,
    string Email,
    IReadOnlyList<string> Roles,
    string AccessToken,
    DateTimeOffset ExpiresAt);

internal static class CustomerRegistrationEndpoints
{
    public static void MapCustomerRegistration(this WebApplication app)
    {
        app.MapPost("/api/auth/register/customer", RegisterCustomerAsync)
            .AllowAnonymous()
            .WithName("RegisterCustomer")
            .WithSummary("Register a customer account")
            .WithDescription("Creates a customer account and returns a signed access token.")
            .Produces<CustomerRegistrationResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status500InternalServerError);
    }

    private static async Task<Results<
        Created<CustomerRegistrationResponse>,
        BadRequest<IReadOnlyDictionary<string, string[]>>,
        Conflict,
        ProblemHttpResult>> RegisterCustomerAsync(
        CustomerRegistrationRequest request,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole<Guid>> roleManager,
        AppDbContext dbContext,
        IConfiguration configuration,
        SymmetricSecurityKey signingKey,
        CancellationToken cancellationToken)
    {
        var fullName = request.FullName?.Trim();
        var email = request.Email?.Trim();
        var password = request.Password;
        var validationErrors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (string.IsNullOrWhiteSpace(fullName))
        {
            validationErrors["FullName"] =
                ["FullName is required."];
        }
        else if (fullName.Length > 100)
        {
            validationErrors["FullName"] =
                ["FullName must be 100 characters or fewer."];
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            validationErrors["Email"] =
                ["Email is required."];
        }
        else
        {
            try
            {
                var parsedEmail = new MailAddress(email);
                if (!string.Equals(parsedEmail.Address, email, StringComparison.OrdinalIgnoreCase))
                {
                    throw new FormatException();
                }
            }
            catch (FormatException)
            {
                validationErrors["Email"] =
                    ["Email must be a valid email address."];
            }

            if (email.Length > 256)
            {
                validationErrors["Email"] =
                    ["Email must be 256 characters or fewer."];
            }
        }

        if (string.IsNullOrEmpty(password))
        {
            validationErrors["Password"] =
                ["Password is required."];
        }
        else if (password.Length > 128)
        {
            validationErrors["Password"] =
                ["Password must be 128 characters or fewer."];
        }

        if (validationErrors.Count > 0)
        {
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(validationErrors);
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

            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                if (createResult.Errors.Any(error =>
                    error.Code.Contains("Duplicate", StringComparison.OrdinalIgnoreCase)))
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return TypedResults.Conflict();
                }

                await transaction.RollbackAsync(cancellationToken);
                var identityErrors = createResult.Errors
                    .GroupBy(error => error.Code.StartsWith("Password", StringComparison.OrdinalIgnoreCase)
                        ? "Password"
                        : "Email")
                    .ToDictionary(
                        group => group.Key,
                        group => group.Select(error => error.Description).ToArray());

                return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(identityErrors);
            }

            var nameClaimResult = await userManager.AddClaimAsync(
                user,
                new Claim(ClaimTypes.Name, normalizedFullName));
            if (!nameClaimResult.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Customer registration failed");
            }

            if (!await roleManager.RoleExistsAsync("Customer"))
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Customer role is unavailable");
            }

            var roleResult = await userManager.AddToRoleAsync(user, "Customer");
            if (!roleResult.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Customer registration failed");
            }

            var (accessToken, expiresAt) = AccessTokenFactory.Create(
                configuration,
                signingKey,
                user.Id,
                normalizedEmail,
                normalizedFullName,
                ["Customer"]);

            var response = new CustomerRegistrationResponse(
                user.Id,
                normalizedFullName,
                normalizedEmail,
                ["Customer"],
                accessToken,
                expiresAt);

            await transaction.CommitAsync(cancellationToken);

            return TypedResults.Created((string?)null, response);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }
}
