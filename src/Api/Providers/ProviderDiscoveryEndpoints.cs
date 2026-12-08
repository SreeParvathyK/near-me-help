// <copyright file="ProviderDiscoveryEndpoints.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using System.Security.Claims;
using LocalService.Domain.Identity;
using LocalService.Domain.Providers;
using LocalService.Domain.Services;
using LocalService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LocalService.Api.Providers;

internal sealed record ProviderDiscoveryLocation(
    string? Locality,
    string City,
    string State,
    string Country,
    string? PostalCode);

internal sealed record ProviderDiscoveryService(
    Guid ServiceId,
    string Name,
    Guid CategoryId,
    string CategoryName,
    int ExperienceYears,
    decimal? StartingPrice);

internal sealed record ProviderDiscoveryArea(
    string? Locality,
    string City,
    string State,
    string Country,
    string? PostalCode);

internal sealed record ProviderDiscoveryItem(
    Guid ProviderId,
    string FullName,
    string? Bio,
    ProviderDiscoveryLocation? Location,
    IReadOnlyList<ProviderDiscoveryService> Services,
    IReadOnlyList<ProviderDiscoveryArea> ServiceAreas);

internal sealed record ProviderDiscoveryPage(
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<ProviderDiscoveryItem> Items);

internal sealed record ProviderDiscoveryAvailability(
    string DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime);

internal sealed record ProviderDiscoveryDetail(
    Guid ProviderId,
    string FullName,
    string? Bio,
    ProviderDiscoveryLocation? Location,
    IReadOnlyList<ProviderDiscoveryService> Services,
    IReadOnlyList<ProviderDiscoveryArea> ServiceAreas,
    IReadOnlyList<ProviderDiscoveryAvailability> Availability);

internal static class ProviderDiscoveryEndpoints
{
    public static void MapProviderDiscovery(this WebApplication app)
    {
        app.MapGet("/api/providers", SearchProvidersAsync)
            .AllowAnonymous()
            .WithName("SearchProviders")
            .WithSummary("Search approved providers")
            .Produces<ProviderDiscoveryPage>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest);

        app.MapGet("/api/providers/{providerId:guid}", GetProviderDetailAsync)
            .AllowAnonymous()
            .WithName("GetProviderDiscoveryDetail")
            .WithSummary("Get an approved provider's public discovery details")
            .Produces<ProviderDiscoveryDetail>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<Results<
        Ok<ProviderDiscoveryPage>,
        BadRequest<IReadOnlyDictionary<string, string[]>>>> SearchProvidersAsync(
        Guid? serviceId,
        Guid? categoryId,
        string? city,
        string? state,
        string? country,
        string? postalCode,
        string? dayOfWeek,
        AppDbContext dbContext,
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = 20)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var normalizedCity = NormalizeFilter(city, "City", 200, errors);
        var normalizedState = NormalizeFilter(state, "State", 200, errors);
        var normalizedCountry = NormalizeFilter(country, "Country", 200, errors);
        var normalizedPostalCode = NormalizeFilter(postalCode, "PostalCode", 32, errors);

        if (serviceId is null && categoryId is null &&
            string.IsNullOrWhiteSpace(normalizedCity))
        {
            errors["Search"] =
                ["At least one of serviceId, categoryId or city is required."];
        }

        if (page < 1)
        {
            errors["Page"] = ["Page must be at least 1."];
        }

        if (pageSize is < 1 or > 50)
        {
            errors["PageSize"] = ["PageSize must be between 1 and 50."];
        }

        DayOfWeek? selectedDay = null;
        if (!string.IsNullOrWhiteSpace(dayOfWeek))
        {
            var dayName = Enum.GetNames<DayOfWeek>()
                .FirstOrDefault(name => string.Equals(
                    name,
                    dayOfWeek.Trim(),
                    StringComparison.OrdinalIgnoreCase));
            if (dayName is null)
            {
                errors["DayOfWeek"] =
                    ["DayOfWeek must be Sunday, Monday, Tuesday, Wednesday, Thursday, Friday or Saturday."];
            }
            else
            {
                selectedDay = Enum.Parse<DayOfWeek>(dayName);
            }
        }

        if (serviceId is not null)
        {
            var serviceExists = await dbContext.Set<Service>()
                .AsNoTracking()
                .AnyAsync(service =>
                    service.Id == serviceId &&
                    service.IsActive &&
                    service.Category.IsActive,
                    cancellationToken);
            if (!serviceExists)
            {
                errors["ServiceId"] =
                    ["ServiceId must reference an existing active service in an active category."];
            }
        }
        else if (categoryId is not null)
        {
            var categoryExists = await dbContext.Set<ServiceCategory>()
                .AsNoTracking()
                .AnyAsync(category =>
                    category.Id == categoryId &&
                    category.IsActive,
                    cancellationToken);
            if (!categoryExists)
            {
                errors["CategoryId"] =
                    ["CategoryId must reference an existing active category."];
            }
        }

        if (errors.Count > 0)
        {
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(errors);
        }

        var query = dbContext.Set<ProviderProfile>()
            .AsNoTracking()
            .Where(profile =>
                profile.VerificationStatus == ProviderVerificationStatus.Approved &&
                profile.ProviderServices.Any(association =>
                    association.IsActive &&
                    association.Service.IsActive &&
                    association.Service.Category.IsActive));

        if (serviceId is not null)
        {
            query = query.Where(profile =>
                profile.ProviderServices.Any(association =>
                    association.IsActive &&
                    association.ServiceId == serviceId &&
                    association.Service.IsActive &&
                    association.Service.Category.IsActive));
        }
        else if (categoryId is not null)
        {
            query = query.Where(profile =>
                profile.ProviderServices.Any(association =>
                    association.IsActive &&
                    association.Service.CategoryId == categoryId &&
                    association.Service.IsActive &&
                    association.Service.Category.IsActive));
        }

        var cityLower = normalizedCity?.ToLower();
        var stateLower = normalizedState?.ToLower();
        var countryLower = normalizedCountry?.ToLower();
        query = query.Where(profile =>
            (normalizedCity == null &&
             normalizedState == null &&
             normalizedCountry == null &&
             normalizedPostalCode == null) ||
            profile.ProviderServiceAreas.Any(area =>
                (normalizedCity == null || area.City.ToLower() == cityLower) &&
                (normalizedState == null || area.State.ToLower() == stateLower) &&
                (normalizedCountry == null || area.Country.ToLower() == countryLower) &&
                (normalizedPostalCode == null || area.PostalCode == normalizedPostalCode)));

        if (selectedDay is not null)
        {
            query = query.Where(profile =>
                profile.ProviderAvailabilities.Any(availability =>
                    availability.DayOfWeek == selectedDay.Value));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var profiles = await query
            .Include(profile => profile.ProviderServices)
                .ThenInclude(association => association.Service)
                .ThenInclude(service => service.Category)
            .Include(profile => profile.ProviderServiceAreas)
            .ToArrayAsync(cancellationToken);

        var ids = profiles.Select(profile => profile.UserId).ToArray();
        var names = await dbContext.Set<IdentityUserClaim<Guid>>()
            .AsNoTracking()
            .Where(claim =>
                ids.Contains(claim.UserId) &&
                claim.ClaimType == ClaimTypes.Name)
            .ToArrayAsync(cancellationToken);
        var namesById = names
            .GroupBy(claim => claim.UserId)
            .ToDictionary(
                group => group.Key,
                group => group
                    .Select(claim => claim.ClaimValue)
                    .FirstOrDefault(claimValue => !string.IsNullOrWhiteSpace(claimValue))
                    ?? string.Empty);

        var items = profiles.Select(profile =>
            {
                var fullName = namesById.TryGetValue(profile.UserId, out var name)
                    ? name
                    : string.Empty;

                var activeServices = profile.ProviderServices
                    .Where(association =>
                        association.IsActive &&
                        association.Service.IsActive &&
                        association.Service.Category.IsActive)
                    .Select(association => new ProviderDiscoveryService(
                        association.ServiceId,
                        association.Service.Name,
                        association.Service.CategoryId,
                        association.Service.Category.Name,
                        association.ExperienceYears,
                        association.StartingPrice))
                    .ToArray();

                var areas = profile.ProviderServiceAreas
                    .OrderBy(area => area.Country, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(area => area.State, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(area => area.City, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(area => area.Locality, StringComparer.OrdinalIgnoreCase)
                    .Select(area => new ProviderDiscoveryArea(
                        area.Locality,
                        area.City,
                        area.State,
                        area.Country,
                        area.PostalCode))
                    .ToArray();

                var locationArea = areas.FirstOrDefault();
                var location = locationArea is null
                    ? null
                    : new ProviderDiscoveryLocation(
                        locationArea.Locality,
                        locationArea.City,
                        locationArea.State,
                        locationArea.Country,
                        locationArea.PostalCode);

                return new
                {
                    Profile = profile,
                    FullName = fullName,
                    Item = new ProviderDiscoveryItem(
                        profile.UserId,
                        fullName,
                        profile.Bio,
                        location,
                        activeServices,
                        areas),
                };
            })
            .OrderBy(candidate => GetSortPrice(
                candidate.Profile,
                serviceId,
                categoryId,
                normalizedCity,
                out var hasPrice)
                is null)
            .ThenBy(candidate =>
            {
                GetSortPrice(
                    candidate.Profile,
                    serviceId,
                    categoryId,
                    normalizedCity,
                    out var hasPrice);
                return candidate.Profile.ProviderServices
                    .Where(association =>
                        association.IsActive &&
                        association.Service.IsActive &&
                        association.Service.Category.IsActive)
                    .Where(association =>
                        serviceId is not null
                            ? association.ServiceId == serviceId
                            : categoryId is not null
                                ? association.Service.CategoryId == categoryId
                                : true)
                    .Where(association => association.StartingPrice.HasValue)
                    .Select(association => association.StartingPrice!.Value)
                    .OrderBy(price => price)
                    .FirstOrDefault();
            })
            .ThenBy(candidate => candidate.FullName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(candidate => candidate.Profile.UserId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(candidate => candidate.Item)
            .ToArray();

        return TypedResults.Ok(new ProviderDiscoveryPage(
            page,
            pageSize,
            totalCount,
            items));
    }

    private static decimal? GetSortPrice(
        ProviderProfile profile,
        Guid? serviceId,
        Guid? categoryId,
        string? city,
        out bool hasPrice)
    {
        var associations = profile.ProviderServices
            .Where(association =>
                association.IsActive &&
                association.Service.IsActive &&
                association.Service.Category.IsActive);

        if (serviceId is not null)
        {
            associations = associations.Where(association =>
                association.ServiceId == serviceId);
        }
        else if (categoryId is not null)
        {
            associations = associations.Where(association =>
                association.Service.CategoryId == categoryId);
        }

        var price = associations
            .Where(association => association.StartingPrice.HasValue)
            .Select(association => association.StartingPrice!.Value)
            .OrderBy(value => value)
            .Cast<decimal?>()
            .FirstOrDefault();

        hasPrice = price.HasValue;
        return price;
    }

    private static async Task<Results<
        Ok<ProviderDiscoveryDetail>,
        NotFound>> GetProviderDetailAsync(
        Guid providerId,
        AppDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var profile = await dbContext.Set<ProviderProfile>()
            .AsNoTracking()
            .Include(item => item.ProviderServices)
                .ThenInclude(association => association.Service)
                .ThenInclude(service => service.Category)
            .Include(item => item.ProviderServiceAreas)
            .Include(item => item.ProviderAvailabilities)
            .FirstOrDefaultAsync(item =>
                item.UserId == providerId &&
                item.VerificationStatus == ProviderVerificationStatus.Approved &&
                item.ProviderServices.Any(association =>
                    association.IsActive &&
                    association.Service.IsActive &&
                    association.Service.Category.IsActive),
                cancellationToken);
        if (profile is null)
        {
            return TypedResults.NotFound();
        }

        var nameClaim = await dbContext.Set<IdentityUserClaim<Guid>>()
            .AsNoTracking()
            .Where(claim =>
                claim.UserId == providerId &&
                claim.ClaimType == ClaimTypes.Name)
            .Select(claim => claim.ClaimValue)
            .FirstOrDefaultAsync(cancellationToken);

        var activeServices = profile.ProviderServices
            .Where(association =>
                association.IsActive &&
                association.Service.IsActive &&
                association.Service.Category.IsActive)
            .OrderBy(association => association.Service.Category.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(association => association.Service.Name, StringComparer.OrdinalIgnoreCase)
            .Select(association => new ProviderDiscoveryService(
                association.ServiceId,
                association.Service.Name,
                association.Service.CategoryId,
                association.Service.Category.Name,
                association.ExperienceYears,
                association.StartingPrice))
            .ToArray();

        var areas = profile.ProviderServiceAreas
            .OrderBy(area => area.Country, StringComparer.OrdinalIgnoreCase)
            .ThenBy(area => area.State, StringComparer.OrdinalIgnoreCase)
            .ThenBy(area => area.City, StringComparer.OrdinalIgnoreCase)
            .ThenBy(area => area.Locality, StringComparer.OrdinalIgnoreCase)
            .Select(area => new ProviderDiscoveryArea(
                area.Locality,
                area.City,
                area.State,
                area.Country,
                area.PostalCode))
            .ToArray();

        var locationArea = areas.FirstOrDefault();
        var location = locationArea is null
            ? null
            : new ProviderDiscoveryLocation(
                locationArea.Locality,
                locationArea.City,
                locationArea.State,
                locationArea.Country,
                locationArea.PostalCode);

        var availability = profile.ProviderAvailabilities
            .OrderBy(interval => (int)interval.DayOfWeek)
            .ThenBy(interval => interval.StartTime)
            .ThenBy(interval => interval.EndTime)
            .Select(interval => new ProviderDiscoveryAvailability(
                interval.DayOfWeek.ToString(),
                interval.StartTime,
                interval.EndTime))
            .ToArray();

        return TypedResults.Ok(new ProviderDiscoveryDetail(
            providerId,
            nameClaim ?? string.Empty,
            profile.Bio,
            location,
            activeServices,
            areas,
            availability));
    }

    private static string? NormalizeFilter(
        string? value,
        string field,
        int maxLength,
        Dictionary<string, string[]> errors)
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
}
