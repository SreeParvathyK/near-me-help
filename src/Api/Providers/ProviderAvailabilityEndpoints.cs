// <copyright file="ProviderAvailabilityEndpoints.cs" justification="For M.Tech final year academic dissertation">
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

internal sealed record ProviderAvailabilityRequest(
    string? DayOfWeek,
    TimeOnly? StartTime,
    TimeOnly? EndTime);

internal sealed record ProviderAvailabilityResponse(
    string DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime);

internal static class ProviderAvailabilityEndpoints
{
    private const int MaxIntervals = 20;

    public static void MapProviderAvailability(this WebApplication app)
    {
        app.MapGet("/api/providers/me/availability", GetMyAvailabilityAsync)
            .RequireAuthorization(policy => policy.RequireRole("Provider"))
            .WithName("GetMyProviderAvailability")
            .WithSummary("Get the authenticated provider's weekly availability")
            .Produces<IReadOnlyList<ProviderAvailabilityResponse>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        app.MapPut("/api/providers/me/availability", ReplaceMyAvailabilityAsync)
            .RequireAuthorization(policy => policy.RequireRole("Provider"))
            .WithName("ReplaceMyProviderAvailability")
            .WithSummary("Replace the authenticated provider's weekly availability")
            .WithDescription("Times are provider-local wall-clock times; no time zone conversion is applied.")
            .Produces<IReadOnlyList<ProviderAvailabilityResponse>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<Results<
        Ok<IReadOnlyList<ProviderAvailabilityResponse>>,
        NotFound,
        UnauthorizedHttpResult>> GetMyAvailabilityAsync(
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

        var intervals = await LoadResponsesAsync(dbContext, providerId, cancellationToken);
        return TypedResults.Ok(intervals);
    }

    private static async Task<Results<
        Ok<IReadOnlyList<ProviderAvailabilityResponse>>,
        BadRequest<IReadOnlyDictionary<string, string[]>>,
        NotFound,
        UnauthorizedHttpResult>> ReplaceMyAvailabilityAsync(
        IReadOnlyList<ProviderAvailabilityRequest?>? availability,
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
        if (availability is null)
        {
            errors["Availability"] = ["Availability must be provided."];
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(errors);
        }

        if (availability.Count > MaxIntervals)
        {
            errors["Availability"] =
                [$"Availability must contain {MaxIntervals} entries or fewer."];
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(errors);
        }

        var intervals = new List<Interval>(availability.Count);
        for (var index = 0; index < availability.Count; index++)
        {
            var item = availability[index];
            var prefix = $"Availability[{index}]";
            if (item is null)
            {
                errors[prefix] = ["Availability entry must not be null."];
                continue;
            }

            var valid = true;
            var dayText = item.DayOfWeek?.Trim();
            var dayName = string.IsNullOrEmpty(dayText)
                ? null
                : Enum.GetNames<DayOfWeek>().FirstOrDefault(name =>
                    string.Equals(name, dayText, StringComparison.OrdinalIgnoreCase));
            if (string.IsNullOrEmpty(dayText))
            {
                errors[$"{prefix}.DayOfWeek"] = ["DayOfWeek is required."];
                valid = false;
            }
            else if (dayName is null)
            {
                errors[$"{prefix}.DayOfWeek"] =
                    ["DayOfWeek must be Sunday, Monday, Tuesday, Wednesday, Thursday, Friday or Saturday."];
                valid = false;
            }

            if (item.StartTime is null)
            {
                errors[$"{prefix}.StartTime"] = ["StartTime is required."];
                valid = false;
            }

            if (item.EndTime is null)
            {
                errors[$"{prefix}.EndTime"] = ["EndTime is required."];
                valid = false;
            }

            if (!valid)
            {
                continue;
            }

            var start = TruncateToMicroseconds(item.StartTime!.Value);
            var end = TruncateToMicroseconds(item.EndTime!.Value);
            if (end <= start)
            {
                errors[$"{prefix}.EndTime"] = ["EndTime must be later than StartTime."];
                continue;
            }

            intervals.Add(new Interval(index, Enum.Parse<DayOfWeek>(dayName!), start, end));
        }

        foreach (var dayGroup in intervals.GroupBy(interval => interval.Day))
        {
            Interval? previous = null;
            foreach (var current in dayGroup
                .OrderBy(interval => interval.Start)
                .ThenBy(interval => interval.End)
                .ThenBy(interval => interval.Index))
            {
                if (previous is not null && current.Start < previous.End)
                {
                    errors[$"Availability[{current.Index}]"] =
                        [$"Interval overlaps Availability[{previous.Index}] on the same day."];
                }

                previous = previous is null || current.End > previous.End ? current : previous;
            }
        }

        if (errors.Count > 0)
        {
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(errors);
        }

        var existing = await dbContext.Set<ProviderAvailability>()
            .Where(interval => interval.ProviderId == providerId)
            .OrderBy(interval => interval.CreatedAt)
            .ToListAsync(cancellationToken);

        var existingByKey = new Dictionary<IntervalKey, ProviderAvailability>();
        foreach (var row in existing)
        {
            var key = new IntervalKey(row.DayOfWeek, row.StartTime, row.EndTime);
            if (!existingByKey.TryAdd(key, row))
            {
                dbContext.Remove(row);
            }
        }

        var now = DateTimeOffset.UtcNow;
        foreach (var requested in intervals)
        {
            var key = new IntervalKey(requested.Day, requested.Start, requested.End);
            if (existingByKey.Remove(key))
            {
                continue;
            }

            dbContext.Set<ProviderAvailability>().Add(new ProviderAvailability
            {
                Id = Guid.NewGuid(),
                ProviderId = providerId,
                DayOfWeek = requested.Day,
                StartTime = requested.Start,
                EndTime = requested.End,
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
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.CheckViolation })
        {
            errors["Availability"] = ["Availability contains an invalid interval."];
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(errors);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            return TypedResults.NotFound();
        }

        var saved = await LoadResponsesAsync(dbContext, providerId, cancellationToken);
        return TypedResults.Ok(saved);
    }

    private static async Task<IReadOnlyList<ProviderAvailabilityResponse>> LoadResponsesAsync(
        AppDbContext dbContext, Guid providerId, CancellationToken cancellationToken)
    {
        var rows = await dbContext.Set<ProviderAvailability>()
            .AsNoTracking()
            .Where(interval => interval.ProviderId == providerId)
            .Select(interval => new { interval.DayOfWeek, interval.StartTime, interval.EndTime })
            .ToArrayAsync(cancellationToken);

        return rows
            .OrderBy(row => (int)row.DayOfWeek)
            .ThenBy(row => row.StartTime)
            .ThenBy(row => row.EndTime)
            .Select(row => new ProviderAvailabilityResponse(
                row.DayOfWeek.ToString(),
                row.StartTime,
                row.EndTime))
            .ToArray();
    }

    private static TimeOnly TruncateToMicroseconds(TimeOnly value) =>
        new(value.Ticks - (value.Ticks % 10));

    private static bool TryGetUserId(ClaimsPrincipal principal, out Guid userId)
    {
        return Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out userId)
            || Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out userId);
    }

    private readonly record struct IntervalKey(DayOfWeek Day, TimeOnly Start, TimeOnly End);

    private sealed record Interval(int Index, DayOfWeek Day, TimeOnly Start, TimeOnly End);
}
