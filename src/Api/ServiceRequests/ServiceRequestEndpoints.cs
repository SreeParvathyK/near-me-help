// <copyright file="ServiceRequestEndpoints.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using LocalService.Domain.ServiceRequests;
using LocalService.Domain.Services;
using LocalService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace LocalService.Api.ServiceRequests;

internal sealed record CreateServiceRequestRequest(
    string? OriginalDescription,
    Guid? CategoryId,
    Guid? ServiceId,
    string? ProblemDescription,
    string? Urgency,
    DateOnly? PreferredDate,
    TimeOnly? PreferredStartTime,
    TimeOnly? PreferredEndTime,
    string? TimeZoneId,
    string? Locality,
    string? City,
    string? State,
    string? Country,
    string? PostalCode,
    double? Latitude,
    double? Longitude);

internal sealed record ServiceRequestResponse(
    Guid Id,
    string OriginalDescription,
    Guid? CategoryId,
    string? CategoryName,
    Guid? ServiceId,
    string? ServiceName,
    string? ProblemDescription,
    string? Urgency,
    DateOnly PreferredDate,
    TimeOnly PreferredStartTime,
    TimeOnly PreferredEndTime,
    string TimeZoneId,
    string? Locality,
    string City,
    string State,
    string Country,
    string? PostalCode,
    double? Latitude,
    double? Longitude,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

internal static class ServiceRequestEndpoints
{
    public static void MapServiceRequests(this WebApplication app)
    {
        app.MapPost("/api/service-requests", CreateAsync)
            .RequireAuthorization(policy => policy.RequireRole("Customer"))
            .WithName("CreateServiceRequest")
            .WithSummary("Create a customer service request")
            .Produces<ServiceRequestResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        app.MapGet("/api/service-requests/me", GetMyRequestsAsync)
            .RequireAuthorization(policy => policy.RequireRole("Customer"))
            .WithName("GetMyServiceRequests")
            .WithSummary("Get the authenticated customer's service requests")
            .Produces<IReadOnlyList<ServiceRequestResponse>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);
    }

    private static async Task<Results<
        Created<ServiceRequestResponse>,
        BadRequest<IReadOnlyDictionary<string, string[]>>,
        UnauthorizedHttpResult>> CreateAsync(
        CreateServiceRequestRequest request,
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(principal, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var originalDescription = NormalizeRequiredText(
            request.OriginalDescription,
            "OriginalDescription",
            2000,
            errors);
        var problemDescription = NormalizeOptionalText(
            request.ProblemDescription,
            "ProblemDescription",
            2000,
            errors);
        var timeZoneId = NormalizeOptionalText(
            request.TimeZoneId,
            "TimeZoneId",
            100,
            errors);
        var locality = NormalizeOptionalText(
            request.Locality,
            "Locality",
            200,
            errors);
        var city = NormalizeRequiredText(
            request.City,
            "City",
            200,
            errors);
        var state = NormalizeRequiredText(
            request.State,
            "State",
            200,
            errors);
        var country = NormalizeRequiredText(
            request.Country,
            "Country",
            200,
            errors);
        var postalCode = NormalizeOptionalText(
            request.PostalCode,
            "PostalCode",
            32,
            errors);

        ServiceRequestUrgency? urgency = null;
        if (!string.IsNullOrWhiteSpace(request.Urgency))
        {
            var urgencyText = request.Urgency.Trim();
            var matchedName = Enum.GetNames<ServiceRequestUrgency>()
                .FirstOrDefault(name => string.Equals(
                    name,
                    urgencyText,
                    StringComparison.OrdinalIgnoreCase));

            if (matchedName is not null)
            {
                urgency = Enum.Parse<ServiceRequestUrgency>(matchedName);
            }
            else
            {
                errors["Urgency"] =
                    ["Urgency must be Low, Medium, High or Emergency."];
            }
        }

        if (request.CategoryId is null && request.ServiceId is null)
        {
            errors["Service"] =
                ["At least CategoryId or ServiceId must be provided."];
        }

        if (request.PreferredDate is null)
        {
            errors["PreferredDate"] = ["PreferredDate is required."];
        }

        if (request.PreferredStartTime is null)
        {
            errors["PreferredStartTime"] = ["PreferredStartTime is required."];
        }

        if (request.PreferredEndTime is null)
        {
            errors["PreferredEndTime"] = ["PreferredEndTime is required."];
        }
        else if (request.PreferredStartTime is not null &&
                 request.PreferredEndTime <= request.PreferredStartTime)
        {
            errors["PreferredEndTime"] =
                ["PreferredEndTime must be after PreferredStartTime."];
        }

        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            errors["TimeZoneId"] = ["TimeZoneId is required."];
        }

        TimeZoneInfo? preferredTimeZone = null;
        if (!string.IsNullOrWhiteSpace(timeZoneId))
        {
            if (!TryGetTimeZone(timeZoneId, out preferredTimeZone))
            {
                errors["TimeZoneId"] =
                    ["TimeZoneId must be a valid system or IANA time zone ID."];
            }
            else if (request.PreferredDate is not null)
            {
                var currentDate = TimeZoneInfo.ConvertTimeFromUtc(
                    DateTime.UtcNow,
                    preferredTimeZone).Date;
                if (request.PreferredDate.Value <
                    DateOnly.FromDateTime(currentDate))
                {
                    errors["PreferredDate"] =
                        ["PreferredDate cannot be earlier than today in TimeZoneId."];
                }
            }
        }

        if (request.Latitude is < -90 or > 90)
        {
            errors["Latitude"] = ["Latitude must be between -90 and 90."];
        }

        if (request.Longitude is < -180 or > 180)
        {
            errors["Longitude"] = ["Longitude must be between -180 and 180."];
        }

        Service? selectedService = null;
        ServiceCategory? selectedCategory = null;

        if (request.ServiceId is not null)
        {
            selectedService = await dbContext.Set<Service>()
                .AsNoTracking()
                .Include(service => service.Category)
                .FirstOrDefaultAsync(
                    service => service.Id == request.ServiceId &&
                               service.IsActive &&
                               service.Category.IsActive,
                    cancellationToken);

            if (selectedService is null)
            {
                errors["ServiceId"] =
                    ["ServiceId must reference an existing active service in an active category."];
            }
        }

        if (request.CategoryId is not null)
        {
            selectedCategory = await dbContext.Set<ServiceCategory>()
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    category => category.Id == request.CategoryId &&
                                category.IsActive,
                    cancellationToken);

            if (selectedCategory is null)
            {
                errors["CategoryId"] =
                    ["CategoryId must reference an existing active category."];
            }
        }

        if (selectedService is not null &&
            request.CategoryId is not null &&
            selectedService.CategoryId != request.CategoryId)
        {
            errors["CategoryId"] =
                ["CategoryId must match the selected service's category."];
            selectedCategory = null;
        }

        if (errors.Count > 0)
        {
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(errors);
        }

        var now = DateTimeOffset.UtcNow;
        var entity = new LocalService.Domain.ServiceRequests.ServiceRequest
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            OriginalDescription = originalDescription!,
            CategoryId = request.CategoryId ??
                (selectedService is null ? null : selectedService.CategoryId),
            ServiceId = request.ServiceId,
            ProblemDescription = problemDescription,
            Urgency = urgency,
            PreferredDate = request.PreferredDate!.Value,
            PreferredStartTime = request.PreferredStartTime!.Value,
            PreferredEndTime = request.PreferredEndTime!.Value,
            TimeZoneId = timeZoneId!,
            Locality = locality,
            City = city!,
            State = state!,
            Country = country!,
            PostalCode = postalCode,
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            Status = ServiceRequestStatus.Open,
            CreatedAt = now,
            UpdatedAt = now,
        };

        dbContext.Set<LocalService.Domain.ServiceRequests.ServiceRequest>().Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        var categoryName = selectedCategory?.Name ??
            (selectedService is null ? null : selectedService.Category.Name);
        if (request.CategoryId is not null && selectedCategory is not null)
        {
            categoryName = selectedCategory.Name;
        }

        var response = BuildResponse(entity, categoryName, selectedService?.Name);
        return TypedResults.Created((string?)null, response);
    }

    private static async Task<Results<
        Ok<IReadOnlyList<ServiceRequestResponse>>,
        UnauthorizedHttpResult>> GetMyRequestsAsync(
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(principal, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        var requests = await dbContext
            .Set<LocalService.Domain.ServiceRequests.ServiceRequest>()
            .AsNoTracking()
            .Where(request => request.CustomerId == customerId)
            .OrderByDescending(request => request.CreatedAt)
            .Include(request => request.Category)
            .Include(request => request.Service)
            .Select(request => new ServiceRequestResponse(
                request.Id,
                request.OriginalDescription,
                request.CategoryId,
                request.Category != null ? request.Category.Name : null,
                request.ServiceId,
                request.Service != null ? request.Service.Name : null,
                request.ProblemDescription,
                request.Urgency != null ? request.Urgency.ToString() : null,
                request.PreferredDate,
                request.PreferredStartTime,
                request.PreferredEndTime,
                request.TimeZoneId,
                request.Locality,
                request.City,
                request.State,
                request.Country,
                request.PostalCode,
                request.Latitude,
                request.Longitude,
                request.Status.ToString(),
                request.CreatedAt,
                request.UpdatedAt))
            .ToArrayAsync(cancellationToken);

        return TypedResults.Ok<IReadOnlyList<ServiceRequestResponse>>(requests);
    }

    private static ServiceRequestResponse BuildResponse(
        LocalService.Domain.ServiceRequests.ServiceRequest entity,
        string? categoryName,
        string? serviceName)
    {
        return new ServiceRequestResponse(
            entity.Id,
            entity.OriginalDescription,
            entity.CategoryId,
            categoryName,
            entity.ServiceId,
            serviceName,
            entity.ProblemDescription,
            entity.Urgency?.ToString(),
            entity.PreferredDate,
            entity.PreferredStartTime,
            entity.PreferredEndTime,
            entity.TimeZoneId,
            entity.Locality,
            entity.City,
            entity.State,
            entity.Country,
            entity.PostalCode,
            entity.Latitude,
            entity.Longitude,
            entity.Status.ToString(),
            entity.CreatedAt,
            entity.UpdatedAt);
    }

    private static bool TryGetUserId(ClaimsPrincipal principal, out Guid userId)
    {
        return Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out userId)
            || Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out userId);
    }

    internal static bool TryGetTimeZone(string timeZoneId, out TimeZoneInfo timeZone)
    {
        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            if (TimeZoneInfo.TryConvertIanaIdToWindowsId(timeZoneId, out var windowsId))
            {
                try
                {
                    timeZone = TimeZoneInfo.FindSystemTimeZoneById(windowsId);
                    return true;
                }
                catch (TimeZoneNotFoundException)
                {
                }
            }

            timeZone = null!;
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            timeZone = null!;
            return false;
        }
    }

    private static string? NormalizeRequiredText(
        string? value,
        string field,
        int maxLength,
        Dictionary<string, string[]> errors)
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
        }

        return trimmed;
    }

    private static string? NormalizeOptionalText(
        string? value,
        string field,
        int maxLength,
        Dictionary<string, string[]> errors)
    {
        var trimmed = value?.Trim();
        var normalized = string.IsNullOrEmpty(trimmed) ? null : trimmed;
        if (normalized is not null && normalized.Length > maxLength)
        {
            errors[field] = [$"{field} must be {maxLength} characters or fewer."];
        }

        return normalized;
    }
}
