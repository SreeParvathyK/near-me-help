// <copyright file="ProviderRegistrationEndpoints.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using System.Net.Mail;
using System.Security.Claims;
using LocalService.Domain.Identity;
using LocalService.Api.Notifications;
using LocalService.Domain.Notifications;
using LocalService.Domain.Providers;
using LocalService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

namespace LocalService.Api.Auth;

internal sealed record ProviderRegistrationRequest(
    string FullName,
    string Email,
    string Password,
    string City,
    string State,
    string Country,
    string? Bio,
    string? Locality,
    string? PostalCode);

internal static class ProviderRegistrationEndpoints
{
    public static void MapProviderRegistration(this WebApplication app)
    {
        app.MapPost("/api/auth/register/provider", RegisterProviderAsync)
            .AllowAnonymous()
            .WithName("RegisterProvider")
            .WithSummary("Register a provider account")
            .WithDescription(
                "Creates a provider account with a Pending verification profile and returns a signed access token.")
            .Produces<CustomerRegistrationResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status500InternalServerError);
    }

    private static async Task<Results<
        Created<CustomerRegistrationResponse>,
        BadRequest<IReadOnlyDictionary<string, string[]>>,
        Conflict,
        ProblemHttpResult>> RegisterProviderAsync(
        ProviderRegistrationRequest request,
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
        var city = request.City?.Trim();
        var state = request.State?.Trim();
        var country = request.Country?.Trim();
        var bio = NullIfEmpty(request.Bio);
        var locality = NullIfEmpty(request.Locality);
        var postalCode = NullIfEmpty(request.PostalCode);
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

        ValidateRequired(validationErrors, "City", city, 200);
        ValidateRequired(validationErrors, "State", state, 200);
        ValidateRequired(validationErrors, "Country", country, 200);
        ValidateOptional(validationErrors, "Bio", bio, 2000);
        ValidateOptional(validationErrors, "Locality", locality, 200);
        ValidateOptional(validationErrors, "PostalCode", postalCode, 32);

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
                    title: "Provider registration failed");
            }

            if (!await roleManager.RoleExistsAsync("Provider"))
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Provider role is unavailable");
            }

            var roleResult = await userManager.AddToRoleAsync(user, "Provider");
            if (!roleResult.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Provider registration failed");
            }

            var now = DateTimeOffset.UtcNow;
            dbContext.Set<ProviderProfile>().Add(new ProviderProfile
            {
                UserId = user.Id,
                Bio = bio,
                VerificationStatus = ProviderVerificationStatus.Pending,
                Locality = locality,
                City = city,
                State = state,
                Country = country,
                PostalCode = postalCode,
                CreatedAt = now,
                UpdatedAt = now,
            });

            await VerificationNotificationHelper.AddAdminNotificationsAsync(
                dbContext,
                userManager,
                user.Id,
                NotificationType.ProviderVerificationRequested,
                "New provider registration",
                "A new provider account is awaiting verification.",
                $"provider-verification-requested:{user.Id}",
                now,
                cancellationToken);

            await dbContext.SaveChangesAsync(cancellationToken);

            var (accessToken, expiresAt) = AccessTokenFactory.Create(
                configuration,
                signingKey,
                user.Id,
                normalizedEmail,
                normalizedFullName,
                ["Provider"]);

            var response = new CustomerRegistrationResponse(
                user.Id,
                normalizedFullName,
                normalizedEmail,
                ["Provider"],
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

    private static string? NullIfEmpty(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static void ValidateRequired(
        Dictionary<string, string[]> errors, string field, string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors[field] = [$"{field} is required."];
        }
        else if (value.Length > maxLength)
        {
            errors[field] = [$"{field} must be {maxLength} characters or fewer."];
        }
    }

    private static void ValidateOptional(
        Dictionary<string, string[]> errors, string field, string? value, int maxLength)
    {
        if (value is not null && value.Length > maxLength)
        {
            errors[field] = [$"{field} must be {maxLength} characters or fewer."];
        }
    }
}
