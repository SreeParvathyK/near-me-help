// <copyright file="ServiceEndpoints.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using LocalService.Domain.Providers;
using LocalService.Domain.Services;
using LocalService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace LocalService.Api.Providers;

internal sealed record ServiceCatalogCategoryResponse(
    Guid Id,
    string Name,
    string? Description,
    IReadOnlyList<ServiceCatalogItemResponse> Services);

internal sealed record ServiceCatalogItemResponse(
    Guid Id,
    string Name,
    string? Description);

internal sealed record ProviderServiceSelectionRequest(
    Guid ServiceId,
    int ExperienceYears,
    decimal? StartingPrice);

internal sealed record ProviderServiceResponse(
    Guid ServiceId,
    string ServiceName,
    Guid CategoryId,
    string CategoryName,
    int ExperienceYears,
    decimal? StartingPrice,
    bool IsActive);

internal static class ServiceEndpoints
{
    public static void MapProviderServices(this WebApplication app)
    {
        app.MapGet("/api/services", GetServiceCatalogAsync)
            .AllowAnonymous()
            .WithName("GetServiceCatalog")
            .WithSummary("Get active service categories and services")
            .WithDescription("Returns active categories and their active services.")
            .Produces<IReadOnlyList<ServiceCatalogCategoryResponse>>(StatusCodes.Status200OK);

        app.MapGet("/api/providers/me/services", GetMyServicesAsync)
            .RequireAuthorization(policy => policy.RequireRole("Provider"))
            .WithName("GetMyProviderServices")
            .WithSummary("Get the authenticated provider's selected services")
            .Produces<IReadOnlyList<ProviderServiceResponse>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        app.MapPut("/api/providers/me/services", ReplaceMyServicesAsync)
            .RequireAuthorization(policy => policy.RequireRole("Provider"))
            .WithName("ReplaceMyProviderServices")
            .WithSummary("Replace the authenticated provider's active service selections")
            .Produces<IReadOnlyList<ProviderServiceResponse>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<Ok<IReadOnlyList<ServiceCatalogCategoryResponse>>> GetServiceCatalogAsync(
        AppDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var categories = await LoadActiveCatalogueAsync(dbContext, cancellationToken);

        return TypedResults.Ok<IReadOnlyList<ServiceCatalogCategoryResponse>>(categories);
    }

    internal static async Task<IReadOnlyList<ServiceCatalogCategoryResponse>> LoadActiveCatalogueAsync(
        AppDbContext dbContext,
        CancellationToken cancellationToken)
    {
        return await dbContext.Set<ServiceCategory>()
            .AsNoTracking()
            .Where(category => category.IsActive)
            .OrderBy(category => category.Name)
            .Select(category => new ServiceCatalogCategoryResponse(
                category.Id,
                category.Name,
                category.Description,
                category.Services
                    .Where(service => service.IsActive)
                    .OrderBy(service => service.Name)
                    .Select(service => new ServiceCatalogItemResponse(
                        service.Id,
                        service.Name,
                        service.Description))
                    .ToArray()))
            .ToArrayAsync(cancellationToken);
    }

    private static async Task<Results<
        Ok<IReadOnlyList<ProviderServiceResponse>>,
        NotFound,
        UnauthorizedHttpResult>> GetMyServicesAsync(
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

        var selections = await dbContext.Set<ProviderService>()
            .AsNoTracking()
            .Where(selection => selection.ProviderId == providerId)
            .OrderBy(selection => selection.Service.Category.Name)
            .ThenBy(selection => selection.Service.Name)
            .Select(selection => new ProviderServiceResponse(
                selection.ServiceId,
                selection.Service.Name,
                selection.Service.CategoryId,
                selection.Service.Category.Name,
                selection.ExperienceYears,
                selection.StartingPrice,
                selection.IsActive))
            .ToArrayAsync(cancellationToken);

        return TypedResults.Ok<IReadOnlyList<ProviderServiceResponse>>(selections);
    }

    private static async Task<Results<
        Ok<IReadOnlyList<ProviderServiceResponse>>,
        BadRequest<IReadOnlyDictionary<string, string[]>>,
        NotFound,
        UnauthorizedHttpResult>> ReplaceMyServicesAsync(
        IReadOnlyList<ProviderServiceSelectionRequest?>? selections,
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
        if (selections is null)
        {
            errors["Selections"] = ["Selections must be provided."];
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(errors);
        }

        if (selections.Count > 50)
        {
            errors["Selections"] =
                ["Selections must contain 50 entries or fewer."];
        }

        var seen = new HashSet<Guid>();
        for (var index = 0; index < selections.Count; index++)
        {
            var selection = selections[index];
            if (selection is null)
            {
                errors[$"Selections[{index}]"] =
                    ["Selection entry must not be null."];
                continue;
            }

            if (!seen.Add(selection.ServiceId))
            {
                errors[$"Selections[{index}].ServiceId"] =
                    ["Duplicate ServiceId. Each selected service must be unique."];
            }

            if (selection.ExperienceYears is < 0 or > 80)
            {
                errors[$"Selections[{index}].ExperienceYears"] =
                    ["ExperienceYears must be between 0 and 80."];
            }

            if (!IsValidStartingPrice(selection.StartingPrice))
            {
                errors[$"Selections[{index}].StartingPrice"] =
                    ["StartingPrice must be null or greater than or equal to 0 and fit decimal(10,2)."];
            }
        }

        if (errors.Count > 0)
        {
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(errors);
        }

        var validSelections = selections
            .OfType<ProviderServiceSelectionRequest>()
            .ToArray();

        var requestedIds = validSelections.Select(selection => selection.ServiceId).ToArray();
        var availableServices = requestedIds.Length == 0
            ? new Dictionary<Guid, Service>()
            : await dbContext.Set<Service>()
                .AsNoTracking()
                .Include(service => service.Category)
                .Where(service =>
                    requestedIds.Contains(service.Id) &&
                    service.IsActive &&
                    service.Category.IsActive)
                .ToDictionaryAsync(service => service.Id, cancellationToken);

        for (var index = 0; index < validSelections.Length; index++)
        {
            var serviceId = validSelections[index].ServiceId;
            if (!availableServices.ContainsKey(serviceId))
            {
                errors[$"Selections[{index}].ServiceId"] =
                    ["ServiceId must reference an existing active service in an active category."];
            }
        }

        if (errors.Count > 0)
        {
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(errors);
        }

        await using var transaction = await dbContext.Database
            .BeginTransactionAsync(cancellationToken);

        try
        {
            var existing = await dbContext.Set<ProviderService>()
                .Where(association => association.ProviderId == providerId)
                .ToDictionaryAsync(association => association.ServiceId, cancellationToken);

            var now = DateTimeOffset.UtcNow;
            var requestedLookup = validSelections.ToDictionary(selection => selection.ServiceId);

            foreach (var association in existing.Values)
            {
                if (requestedLookup.TryGetValue(association.ServiceId, out var selection))
                {
                    association.ExperienceYears = selection.ExperienceYears;
                    association.StartingPrice = selection.StartingPrice;
                    association.IsActive = true;
                    association.UpdatedAt = now;
                }
                else if (association.IsActive)
                {
                    association.IsActive = false;
                    association.UpdatedAt = now;
                }
            }

            foreach (var selection in validSelections)
            {
                if (existing.ContainsKey(selection.ServiceId))
                {
                    continue;
                }

                dbContext.Set<ProviderService>().Add(new ProviderService
                {
                    ProviderId = providerId,
                    ServiceId = selection.ServiceId,
                    ExperienceYears = selection.ExperienceYears,
                    StartingPrice = selection.StartingPrice,
                    IsActive = true,
                    CreatedAt = now,
                    UpdatedAt = now,
                });
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        var updated = await dbContext.Set<ProviderService>()
            .AsNoTracking()
            .Where(selection => selection.ProviderId == providerId)
            .OrderBy(selection => selection.Service.Category.Name)
            .ThenBy(selection => selection.Service.Name)
            .Select(selection => new ProviderServiceResponse(
                selection.ServiceId,
                selection.Service.Name,
                selection.Service.CategoryId,
                selection.Service.Category.Name,
                selection.ExperienceYears,
                selection.StartingPrice,
                selection.IsActive))
            .ToArrayAsync(cancellationToken);

        return TypedResults.Ok<IReadOnlyList<ProviderServiceResponse>>(updated);
    }

    private static bool TryGetUserId(ClaimsPrincipal principal, out Guid userId)
    {
        var userIdValue = principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return Guid.TryParse(userIdValue, out userId);
    }

    private static bool IsValidStartingPrice(decimal? startingPrice)
    {
        if (startingPrice is null)
        {
            return true;
        }

        var value = startingPrice.Value;
        return value >= 0 &&
            value <= 99_999_999.99m &&
            value == decimal.Round(value, 2);
    }
}
