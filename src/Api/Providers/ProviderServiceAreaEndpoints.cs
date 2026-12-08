// <copyright file="ProviderServiceAreaEndpoints.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using LocalService.Domain.Providers;
using LocalService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LocalService.Api.Providers;

internal sealed record ProviderServiceAreaRequest(
    string? Locality,
    string? City,
    string? State,
    string? Country,
    string? PostalCode);

internal sealed record ProviderServiceAreaResponse(
    string? Locality,
    string City,
    string State,
    string Country,
    string? PostalCode);

internal static class ProviderServiceAreaEndpoints
{
    private const int MaxAreas = 20;

    public static void MapProviderServiceAreas(this WebApplication app)
    {
        app.MapGet("/api/providers/me/service-areas", GetMyServiceAreasAsync)
            .RequireAuthorization(policy => policy.RequireRole("Provider"))
            .WithName("GetMyProviderServiceAreas")
            .WithSummary("Get the authenticated provider's service areas")
            .Produces<IReadOnlyList<ProviderServiceAreaResponse>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        app.MapPut("/api/providers/me/service-areas", ReplaceMyServiceAreasAsync)
            .RequireAuthorization(policy => policy.RequireRole("Provider"))
            .WithName("ReplaceMyProviderServiceAreas")
            .WithSummary("Replace the authenticated provider's service areas")
            .Produces<IReadOnlyList<ProviderServiceAreaResponse>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);
    }

    private static async Task<Results<
        Ok<IReadOnlyList<ProviderServiceAreaResponse>>,
        NotFound,
        UnauthorizedHttpResult>> GetMyServiceAreasAsync(
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(principal, out var providerId))
        {
            return TypedResults.Unauthorized();
        }

        var profileExists = await dbContext.Set<ProviderProfile>()
            .AsNoTracking()
            .AnyAsync(profile => profile.UserId == providerId, cancellationToken);
        if (!profileExists)
        {
            return TypedResults.NotFound();
        }

        var areas = await dbContext.Set<ProviderServiceArea>()
            .AsNoTracking()
            .Where(area => area.ProviderId == providerId)
            .OrderBy(area => area.Country)
            .ThenBy(area => area.State)
            .ThenBy(area => area.City)
            .ThenBy(area => area.Locality)
            .Select(area => new ProviderServiceAreaResponse(
                area.Locality,
                area.City,
                area.State,
                area.Country,
                area.PostalCode))
            .ToArrayAsync(cancellationToken);

        return TypedResults.Ok<IReadOnlyList<ProviderServiceAreaResponse>>(areas);
    }

    private static async Task<Results<
        Ok<IReadOnlyList<ProviderServiceAreaResponse>>,
        BadRequest<IReadOnlyDictionary<string, string[]>>,
        Conflict,
        NotFound,
        UnauthorizedHttpResult>> ReplaceMyServiceAreasAsync(
        IReadOnlyList<ProviderServiceAreaRequest?>? areas,
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(principal, out var providerId))
        {
            return TypedResults.Unauthorized();
        }

        var profileExists = await dbContext.Set<ProviderProfile>()
            .AsNoTracking()
            .AnyAsync(profile => profile.UserId == providerId, cancellationToken);
        if (!profileExists)
        {
            return TypedResults.NotFound();
        }

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (areas is null)
        {
            errors["ServiceAreas"] = ["ServiceAreas must be provided."];
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(errors);
        }

        if (areas.Count > MaxAreas)
        {
            errors["ServiceAreas"] =
                [$"ServiceAreas must contain {MaxAreas} entries or fewer."];
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(errors);
        }

        var normalized = new List<NormalizedArea>(areas.Count);
        var seen = new HashSet<AreaKey>();
        for (var index = 0; index < areas.Count; index++)
        {
            var area = areas[index];
            if (area is null)
            {
                errors[$"ServiceAreas[{index}]"] = ["Service area entry must not be null."];
                continue;
            }

            var prefix = $"ServiceAreas[{index}]";
            var locality = NormalizeOptional(area.Locality, $"{prefix}.Locality", 200, errors);
            var city = NormalizeRequired(area.City, $"{prefix}.City", 200, errors);
            var state = NormalizeRequired(area.State, $"{prefix}.State", 200, errors);
            var country = NormalizeRequired(area.Country, $"{prefix}.Country", 200, errors);
            var postalCode = NormalizeOptional(area.PostalCode, $"{prefix}.PostalCode", 32, errors);

            if (city is null || state is null || country is null)
            {
                continue;
            }

            var candidate = new NormalizedArea(locality, city, state, country, postalCode);
            if (!seen.Add(candidate.Key))
            {
                errors[prefix] = ["Duplicate service area. Each area must be unique."];
                continue;
            }

            normalized.Add(candidate);
        }

        if (errors.Count > 0)
        {
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(errors);
        }

        var existing = await dbContext.Set<ProviderServiceArea>()
            .Where(area => area.ProviderId == providerId)
            .OrderBy(area => area.CreatedAt)
            .ToListAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var existingByKey = new Dictionary<AreaKey, ProviderServiceArea>();
        foreach (var area in existing)
        {
            var key = AreaKey.From(area.Locality, area.City, area.State, area.Country, area.PostalCode);
            if (!existingByKey.TryAdd(key, area))
            {
                dbContext.Remove(area);
            }
        }

        foreach (var requested in normalized)
        {
            if (existingByKey.Remove(requested.Key, out var match))
            {
                if (!string.Equals(match.Locality, requested.Locality, StringComparison.Ordinal) ||
                    !string.Equals(match.City, requested.City, StringComparison.Ordinal) ||
                    !string.Equals(match.State, requested.State, StringComparison.Ordinal) ||
                    !string.Equals(match.Country, requested.Country, StringComparison.Ordinal) ||
                    !string.Equals(match.PostalCode, requested.PostalCode, StringComparison.Ordinal))
                {
                    match.Locality = requested.Locality;
                    match.City = requested.City;
                    match.State = requested.State;
                    match.Country = requested.Country;
                    match.PostalCode = requested.PostalCode;
                    match.UpdatedAt = now;
                }

                continue;
            }

            dbContext.Set<ProviderServiceArea>().Add(new ProviderServiceArea
            {
                Id = Guid.NewGuid(),
                ProviderId = providerId,
                Locality = requested.Locality,
                City = requested.City,
                State = requested.State,
                Country = requested.Country,
                PostalCode = requested.PostalCode,
                CreatedAt = now,
                UpdatedAt = now,
            });
        }

        foreach (var removed in existingByKey.Values)
        {
            dbContext.Remove(removed);
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return TypedResults.Conflict();
        }

        var saved = await dbContext.Set<ProviderServiceArea>()
            .AsNoTracking()
            .Where(area => area.ProviderId == providerId)
            .OrderBy(area => area.Country)
            .ThenBy(area => area.State)
            .ThenBy(area => area.City)
            .ThenBy(area => area.Locality)
            .Select(area => new ProviderServiceAreaResponse(
                area.Locality,
                area.City,
                area.State,
                area.Country,
                area.PostalCode))
            .ToArrayAsync(cancellationToken);

        return TypedResults.Ok<IReadOnlyList<ProviderServiceAreaResponse>>(saved);
    }

    private static bool TryGetUserId(ClaimsPrincipal principal, out Guid userId)
    {
        return Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out userId)
            || Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out userId);
    }

    private static string? NormalizeRequired(
        string? value, string field, int maxLength, Dictionary<string, string[]> errors)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            errors[field] = [$"{field} is required."];
            return null;
        }

        if (trimmed.Length > maxLength)
        {
            errors[field] = [$"{field} must be {maxLength} characters or fewer."];
            return null;
        }

        return trimmed;
    }

    private static string? NormalizeOptional(
        string? value, string field, int maxLength, Dictionary<string, string[]> errors)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > maxLength)
        {
            errors[field] = [$"{field} must be {maxLength} characters or fewer."];
            return null;
        }

        return trimmed;
    }

    private readonly record struct AreaKey(
        string Locality,
        string City,
        string State,
        string Country,
        string PostalCode)
    {
        public static AreaKey From(
            string? locality, string city, string state, string country, string? postalCode) =>
            new(
                locality?.Trim().ToLowerInvariant() ?? string.Empty,
                city.Trim().ToLowerInvariant(),
                state.Trim().ToLowerInvariant(),
                country.Trim().ToLowerInvariant(),
                postalCode?.Trim().ToLowerInvariant() ?? string.Empty);
    }

    private sealed record NormalizedArea(
        string? Locality,
        string City,
        string State,
        string Country,
        string? PostalCode)
    {
        public AreaKey Key { get; } = AreaKey.From(Locality, City, State, Country, PostalCode);
    }
}
