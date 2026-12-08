// <copyright file="ProviderProfileEndpoints.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using LocalService.Domain.Identity;
using LocalService.Domain.Providers;
using LocalService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LocalService.Api.Providers;

/// <summary>The authenticated provider's own profile.</summary>
internal sealed record ProviderProfileResponse(
    string FullName,
    string Email,
    string? Bio,
    string? Locality,
    string? City,
    string? State,
    string? Country,
    string? PostalCode,
    string VerificationStatus);

internal sealed record ProviderProfileUpdateRequest(
    string? Bio,
    string? Locality,
    string? City,
    string? State,
    string? Country,
    string? PostalCode);

internal static class ProviderProfileEndpoints
{
    public static void MapProviderProfile(this WebApplication app)
    {
        app.MapGet("/api/providers/me", GetMyProfileAsync)
            .RequireAuthorization(policy => policy.RequireRole("Provider"))
            .WithName("GetMyProviderProfile")
            .WithSummary("Get the authenticated provider's profile")
            .WithDescription("Returns the profile of the provider identified by the access token.")
            .Produces<ProviderProfileResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        app.MapPut("/api/providers/me", UpdateMyProfileAsync)
            .RequireAuthorization(policy => policy.RequireRole("Provider"))
            .WithName("UpdateMyProviderProfile")
            .WithSummary("Update the authenticated provider's profile")
            .WithDescription("Replaces the editable profile fields of the provider identified by the access token.")
            .Produces<ProviderProfileResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<Results<
        Ok<ProviderProfileResponse>,
        NotFound,
        UnauthorizedHttpResult>> GetMyProfileAsync(
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        CancellationToken cancellationToken)
    {
        var userIdValue = principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (!Guid.TryParse(userIdValue, out var userId))
        {
            return TypedResults.Unauthorized();
        }

        var profile = await dbContext.Set<ProviderProfile>()
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.UserId == userId, cancellationToken);
        if (profile is null)
        {
            return TypedResults.NotFound();
        }

        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return TypedResults.NotFound();
        }

        return TypedResults.Ok(await BuildResponseAsync(userManager, user, profile));
    }

    private static async Task<Results<
        Ok<ProviderProfileResponse>,
        BadRequest<IReadOnlyDictionary<string, string[]>>,
        NotFound,
        UnauthorizedHttpResult>> UpdateMyProfileAsync(
        ProviderProfileUpdateRequest request,
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        CancellationToken cancellationToken)
    {
        var userIdValue = principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (!Guid.TryParse(userIdValue, out var userId))
        {
            return TypedResults.Unauthorized();
        }

        var bio = NullIfEmpty(request.Bio);
        var locality = NullIfEmpty(request.Locality);
        var city = NullIfEmpty(request.City);
        var state = NullIfEmpty(request.State);
        var country = NullIfEmpty(request.Country);
        var postalCode = NullIfEmpty(request.PostalCode);
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        ValidateOptional(errors, "Bio", bio, 1000);
        ValidateOptional(errors, "Locality", locality, 100);
        ValidateRequired(errors, "City", city, 100);
        ValidateRequired(errors, "State", state, 100);
        ValidateRequired(errors, "Country", country, 100);
        ValidateOptional(errors, "PostalCode", postalCode, 20);

        if (errors.Count > 0)
        {
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(errors);
        }

        var profile = await dbContext.Set<ProviderProfile>()
            .FirstOrDefaultAsync(candidate => candidate.UserId == userId, cancellationToken);
        if (profile is null)
        {
            return TypedResults.NotFound();
        }

        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return TypedResults.NotFound();
        }

        profile.Bio = bio;
        profile.Locality = locality;
        profile.City = city;
        profile.State = state;
        profile.Country = country;
        profile.PostalCode = postalCode;
        profile.UpdatedAt = DateTimeOffset.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(await BuildResponseAsync(userManager, user, profile));
    }

    private static async Task<ProviderProfileResponse> BuildResponseAsync(
        UserManager<ApplicationUser> userManager,
        ApplicationUser user,
        ProviderProfile profile)
    {
        var email = user.Email ?? string.Empty;
        var claims = await userManager.GetClaimsAsync(user);
        var fullName = claims.FirstOrDefault(claim => claim.Type == ClaimTypes.Name)?.Value
            ?? email;

        return new ProviderProfileResponse(
            fullName,
            email,
            profile.Bio,
            profile.Locality,
            profile.City,
            profile.State,
            profile.Country,
            profile.PostalCode,
            profile.VerificationStatus.ToString());
    }

    private static string? NullIfEmpty(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static void ValidateRequired(
        Dictionary<string, string[]> errors, string field, string? value, int maxLength)
    {
        if (value is null)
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
