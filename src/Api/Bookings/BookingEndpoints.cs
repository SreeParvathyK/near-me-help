// <copyright file="BookingEndpoints.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using LocalService.Domain.Bookings;
using LocalService.Domain.Identity;
using LocalService.Domain.Notifications;
using LocalService.Domain.Providers;
using LocalService.Domain.ServiceRequests;
using LocalService.Domain.Services;
using LocalService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LocalService.Api.Bookings;

internal sealed record CreateBookingRequest(Guid ProviderId);

internal sealed record CancelBookingRequest(string? Reason);

internal sealed record BookingServiceRequestSummary(
    Guid Id,
    string OriginalDescription,
    Guid? CategoryId,
    string? CategoryName,
    Guid? ServiceId,
    string? ServiceName,
    string Status,
    DateOnly PreferredDate,
    TimeOnly PreferredStartTime,
    TimeOnly PreferredEndTime,
    string TimeZoneId,
    string? Locality,
    string City,
    string State,
    string Country,
    string? PostalCode);

internal sealed record BookingResponse(
    Guid Id,
    Guid ServiceRequestId,
    Guid ProviderId,
    string Status,
    DateTimeOffset? ProviderResponseAt,
    string? CancellationActor,
    string? CancellationReason,
    DateTimeOffset? CancelledAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    bool HasReview,
    BookingServiceRequestSummary ServiceRequest);

internal static class BookingEndpoints
{
    public static void MapBookings(this WebApplication app)
    {
        app.MapPost("/api/service-requests/{requestId:guid}/bookings", CreateAsync)
            .RequireAuthorization(policy => policy.RequireRole("Customer"))
            .WithName("CreateBooking")
            .Produces<BookingResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        app.MapGet("/api/bookings/me", GetCustomerBookingsAsync)
            .RequireAuthorization(policy => policy.RequireRole("Customer"))
            .WithName("GetMyBookings")
            .Produces<IReadOnlyList<BookingResponse>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        app.MapGet("/api/providers/me/bookings", GetProviderBookingsAsync)
            .RequireAuthorization(policy => policy.RequireRole("Provider"))
            .WithName("GetMyProviderBookings")
            .Produces<IReadOnlyList<BookingResponse>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        app.MapPut("/api/providers/me/bookings/{bookingId:guid}/accept", AcceptAsync)
            .RequireAuthorization(policy => policy.RequireRole("Provider"))
            .Produces<BookingResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        app.MapPut("/api/providers/me/bookings/{bookingId:guid}/reject", RejectAsync)
            .RequireAuthorization(policy => policy.RequireRole("Provider"))
            .Produces<BookingResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        app.MapPut("/api/providers/me/bookings/{bookingId:guid}/complete", CompleteAsync)
            .RequireAuthorization(policy => policy.RequireRole("Provider"))
            .Produces<BookingResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        app.MapPut("/api/bookings/{bookingId:guid}/cancel", CancelAsync)
            .RequireAuthorization(policy => policy.RequireAssertion(context =>
                context.User.IsInRole("Customer") ||
                context.User.IsInRole("Provider")))
            .Produces<BookingResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);
    }

    private static async Task<Results<
        Created<BookingResponse>,
        BadRequest<IReadOnlyDictionary<string, string[]>>,
        Conflict,
        NotFound,
        UnauthorizedHttpResult>> CreateAsync(
        Guid requestId,
        CreateBookingRequest request,
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(principal, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        var serviceRequest = await dbContext.Set<LocalService.Domain.ServiceRequests.ServiceRequest>()
            .Include(item => item.Category)
            .Include(item => item.Service)
            .FirstOrDefaultAsync(item =>
                item.Id == requestId &&
                item.CustomerId == customerId,
                cancellationToken);
        if (serviceRequest is null)
        {
            return TypedResults.NotFound();
        }

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (serviceRequest.Status != ServiceRequestStatus.Open)
        {
            errors["ServiceRequest"] =
                ["Only an Open ServiceRequest can receive a booking."];
        }

        var hasAccepted = await dbContext.Set<Booking>()
            .AsNoTracking()
            .AnyAsync(booking =>
                booking.ServiceRequestId == requestId &&
                booking.Status == BookingStatus.Accepted,
                cancellationToken);
        if (hasAccepted)
        {
            errors["ServiceRequest"] =
                ["An Accepted booking already exists for this ServiceRequest."];
        }

        var provider = await dbContext.Set<ProviderProfile>()
            .AsNoTracking()
            .FirstOrDefaultAsync(profile =>
                profile.UserId == request.ProviderId &&
                profile.VerificationStatus == ProviderVerificationStatus.Approved,
                cancellationToken);
        if (provider is null)
        {
            errors["ProviderId"] =
                ["ProviderId must reference an approved provider."];
        }
        else
        {
            var user = await userManager.FindByIdAsync(provider.UserId.ToString());
            if (user is null || !await userManager.IsInRoleAsync(user, "Provider"))
            {
                errors["ProviderId"] =
                    ["ProviderId must reference an approved provider."];
            }
        }

        var matchingService = await dbContext.Set<ProviderService>()
            .AsNoTracking()
            .Include(association => association.Service)
                .ThenInclude(service => service.Category)
            .FirstOrDefaultAsync(association =>
                association.ProviderId == request.ProviderId &&
                association.IsActive &&
                association.Service.IsActive &&
                association.Service.Category.IsActive &&
                (serviceRequest.ServiceId == null ||
                 association.ServiceId == serviceRequest.ServiceId) &&
                (serviceRequest.CategoryId == null ||
                 association.Service.CategoryId == serviceRequest.CategoryId),
                cancellationToken);
        if (matchingService is null)
        {
            errors["ProviderId"] =
                ["ProviderId must be an active provider for the requested category or service."];
        }

        var areaMatches = await dbContext.Set<ProviderServiceArea>()
            .AsNoTracking()
            .AnyAsync(area =>
                area.ProviderId == request.ProviderId &&
                area.City.ToLower() == serviceRequest.City.ToLower() &&
                area.State.ToLower() == serviceRequest.State.ToLower() &&
                area.Country.ToLower() == serviceRequest.Country.ToLower() &&
                (area.PostalCode == null ||
                 serviceRequest.PostalCode == null ||
                 area.PostalCode == serviceRequest.PostalCode) &&
                (area.Locality == null ||
                 serviceRequest.Locality == null ||
                 area.Locality.ToLower() == serviceRequest.Locality.ToLower()),
                cancellationToken);
        if (!areaMatches)
        {
            errors["ProviderId"] =
                ["ProviderId does not serve the ServiceRequest location."];
        }

        if (!TryGetTimeZone(serviceRequest.TimeZoneId, out var timeZone))
        {
            errors["TimeZoneId"] = ["ServiceRequest has an invalid TimeZoneId."];
        }
        else
        {
            var localDate = serviceRequest.PreferredDate;
            var localDay = localDate.ToDateTime(serviceRequest.PreferredStartTime);
            var dayOfWeek = localDay.DayOfWeek;
            var availabilityMatches = await dbContext.Set<ProviderAvailability>()
                .AsNoTracking()
                .AnyAsync(interval =>
                    interval.ProviderId == request.ProviderId &&
                    interval.DayOfWeek == dayOfWeek &&
                    interval.StartTime <= serviceRequest.PreferredStartTime &&
                    interval.EndTime >= serviceRequest.PreferredEndTime,
                    cancellationToken);
            if (!availabilityMatches)
            {
                errors["ProviderId"] =
                    ["ProviderId is not available for the complete requested date and time range."];
            }
        }

        if (errors.Count > 0)
        {
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(errors);
        }

        var now = DateTimeOffset.UtcNow;
        var booking = new LocalService.Domain.Bookings.Booking
        {
            Id = Guid.NewGuid(),
            ServiceRequestId = requestId,
            ProviderId = request.ProviderId,
            Status = BookingStatus.Pending,
            ProviderResponseAt = null,
            CreatedAt = now,
            UpdatedAt = now,
        };
        dbContext.Set<LocalService.Domain.Bookings.Booking>().Add(booking);

        await AddNotificationAsync(
            dbContext,
            request.ProviderId,
            booking.Id,
            NotificationType.NewBookingRequest,
            "New booking request",
            "A customer submitted a booking request.",
            $"booking-request:{booking.Id}",
            now,
            cancellationToken);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return TypedResults.Conflict();
        }

        var response = await BuildResponseAsync(dbContext, booking, cancellationToken);
        return TypedResults.Created((string?)null, response);
    }

    private static async Task<Results<
        Ok<IReadOnlyList<BookingResponse>>,
        UnauthorizedHttpResult>> GetCustomerBookingsAsync(
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(principal, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        var bookings = await dbContext.Set<LocalService.Domain.Bookings.Booking>()
            .AsNoTracking()
            .Include(booking => booking.ServiceRequest)
                .ThenInclude(request => request.Category)
            .Include(booking => booking.ServiceRequest)
                .ThenInclude(request => request.Service)
            .Include(booking => booking.Review)
            .Where(booking => booking.ServiceRequest.CustomerId == customerId)
            .OrderByDescending(booking => booking.CreatedAt)
            .ToArrayAsync(cancellationToken);

        var responses = new List<BookingResponse>(bookings.Length);
        foreach (var booking in bookings)
        {
            responses.Add(BuildResponse(booking));
        }

        return TypedResults.Ok<IReadOnlyList<BookingResponse>>(responses);
    }

    private static async Task<Results<
        Ok<IReadOnlyList<BookingResponse>>,
        UnauthorizedHttpResult>> GetProviderBookingsAsync(
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(principal, out var providerId))
        {
            return TypedResults.Unauthorized();
        }

        var bookings = await dbContext.Set<LocalService.Domain.Bookings.Booking>()
            .AsNoTracking()
            .Include(booking => booking.ServiceRequest)
                .ThenInclude(request => request.Category)
            .Include(booking => booking.ServiceRequest)
                .ThenInclude(request => request.Service)
            .Include(booking => booking.Review)
            .Where(booking => booking.ProviderId == providerId)
            .OrderByDescending(booking => booking.CreatedAt)
            .ToArrayAsync(cancellationToken);

        var responses = new List<BookingResponse>(bookings.Length);
        foreach (var booking in bookings)
        {
            responses.Add(BuildResponse(booking));
        }

        return TypedResults.Ok<IReadOnlyList<BookingResponse>>(responses);
    }

    private static async Task<Results<
        Ok<BookingResponse>,
        Conflict,
        NotFound,
        UnauthorizedHttpResult>> AcceptAsync(
        Guid bookingId,
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        CancellationToken cancellationToken) =>
        await ChangeProviderStatusAsync(
            bookingId,
            principal,
            dbContext,
            BookingStatus.Accepted,
            cancellationToken);

    private static async Task<Results<
        Ok<BookingResponse>,
        Conflict,
        NotFound,
        UnauthorizedHttpResult>> RejectAsync(
        Guid bookingId,
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        CancellationToken cancellationToken) =>
        await ChangeProviderStatusAsync(
            bookingId,
            principal,
            dbContext,
            BookingStatus.Rejected,
            cancellationToken);

    private static async Task<Results<
        Ok<BookingResponse>,
        Conflict,
        NotFound,
        UnauthorizedHttpResult>> ChangeProviderStatusAsync(
        Guid bookingId,
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        BookingStatus targetStatus,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(principal, out var providerId))
        {
            return TypedResults.Unauthorized();
        }

        await using var transaction = await dbContext.Database
            .BeginTransactionAsync(cancellationToken);
        try
        {
            var booking = await dbContext.Set<LocalService.Domain.Bookings.Booking>()
                .Include(item => item.ServiceRequest)
                    .ThenInclude(request => request.Category)
                .Include(item => item.ServiceRequest)
                    .ThenInclude(request => request.Service)
                .FirstOrDefaultAsync(item =>
                    item.Id == bookingId &&
                    item.ProviderId == providerId,
                    cancellationToken);
            if (booking is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.NotFound();
            }

            if (targetStatus == BookingStatus.Accepted &&
                booking.Status != BookingStatus.Pending)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.Conflict();
            }

            if (targetStatus == BookingStatus.Rejected &&
                booking.Status != BookingStatus.Pending)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.Conflict();
            }

            if (targetStatus == BookingStatus.Accepted)
            {
                var anotherAccepted = await dbContext.Set<LocalService.Domain.Bookings.Booking>()
                    .AsNoTracking()
                    .AnyAsync(item =>
                        item.Id != booking.Id &&
                        item.ServiceRequestId == booking.ServiceRequestId &&
                        item.Status == BookingStatus.Accepted,
                        cancellationToken);
                if (anotherAccepted)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return TypedResults.Conflict();
                }
            }

            var now = DateTimeOffset.UtcNow;
            booking.Status = targetStatus;
            booking.ProviderResponseAt = now;
            booking.UpdatedAt = now;

            var notificationType = targetStatus == BookingStatus.Accepted
                ? NotificationType.BookingAccepted
                : NotificationType.BookingRejected;
            await AddNotificationAsync(
                dbContext,
                booking.ServiceRequest.CustomerId,
                booking.Id,
                notificationType,
                targetStatus == BookingStatus.Accepted
                    ? "Booking accepted"
                    : "Booking rejected",
                targetStatus == BookingStatus.Accepted
                    ? "The provider accepted your booking."
                    : "The provider rejected your booking.",
                $"booking-{targetStatus.ToString().ToLowerInvariant()}:{booking.Id}",
                now,
                cancellationToken);

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception)
                when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.Conflict();
            }

            await transaction.CommitAsync(cancellationToken);
            return TypedResults.Ok(BuildResponse(booking));
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static async Task<Results<
        Ok<BookingResponse>,
        Conflict,
        NotFound,
        UnauthorizedHttpResult>> CompleteAsync(
        Guid bookingId,
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(principal, out var providerId))
        {
            return TypedResults.Unauthorized();
        }

        await using var transaction = await dbContext.Database
            .BeginTransactionAsync(cancellationToken);
        try
        {
            var booking = await dbContext.Set<LocalService.Domain.Bookings.Booking>()
                .Include(item => item.ServiceRequest)
                    .ThenInclude(request => request.Category)
                .Include(item => item.ServiceRequest)
                    .ThenInclude(request => request.Service)
                .FirstOrDefaultAsync(item =>
                    item.Id == bookingId &&
                    item.ProviderId == providerId,
                    cancellationToken);
            if (booking is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.NotFound();
            }

            if (booking.Status != BookingStatus.Accepted)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.Conflict();
            }

            var now = DateTimeOffset.UtcNow;
            ApplyCompletion(booking, now);

            await AddNotificationAsync(
                dbContext,
                booking.ServiceRequest.CustomerId,
                booking.Id,
                NotificationType.BookingCompleted,
                "Booking completed",
                "The provider completed your booking.",
                $"booking-completed:{booking.Id}",
                now,
                cancellationToken);

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return TypedResults.Ok(BuildResponse(booking));
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static async Task<Results<
        Ok<BookingResponse>,
        BadRequest<IReadOnlyDictionary<string, string[]>>,
        Conflict,
        NotFound,
        UnauthorizedHttpResult>> CancelAsync(
        Guid bookingId,
        CancelBookingRequest request,
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var reason = string.IsNullOrWhiteSpace(request.Reason)
            ? null
            : request.Reason.Trim();
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (reason is not null && reason.Length > 1000)
        {
            errors["Reason"] = ["Reason must be 1000 characters or fewer."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(errors);
        }

        if (!TryGetUserId(principal, out var actorId))
        {
            return TypedResults.Unauthorized();
        }

        var isCustomer = principal.IsInRole("Customer");
        var isProvider = principal.IsInRole("Provider");
        if (!isCustomer && !isProvider)
        {
            return TypedResults.Unauthorized();
        }

        await using var transaction = await dbContext.Database
            .BeginTransactionAsync(cancellationToken);
        try
        {
            var booking = await dbContext.Set<LocalService.Domain.Bookings.Booking>()
                .Include(item => item.ServiceRequest)
                    .ThenInclude(request => request.Category)
                .Include(item => item.ServiceRequest)
                    .ThenInclude(request => request.Service)
                .FirstOrDefaultAsync(item => item.Id == bookingId, cancellationToken);
            if (booking is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.NotFound();
            }

            var ownsAsCustomer =
                isCustomer &&
                booking.ServiceRequest.CustomerId == actorId;
            var ownsAsProvider =
                isProvider &&
                booking.ProviderId == actorId;

            if (!ownsAsCustomer && !ownsAsProvider)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.Conflict();
            }

            var cancellationActor = ownsAsCustomer
                ? BookingCancellationActor.Customer
                : BookingCancellationActor.Provider;

            if (booking.Status != BookingStatus.Pending &&
                booking.Status != BookingStatus.Accepted)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.Conflict();
            }

            var now = DateTimeOffset.UtcNow;
            booking.Status = BookingStatus.Cancelled;
            booking.CancellationActor = cancellationActor;
            booking.CancellationReason = reason;
            booking.CancelledAt = now;
            booking.UpdatedAt = now;

            var recipientId = ownsAsCustomer
                ? booking.ProviderId
                : booking.ServiceRequest.CustomerId;
            var notificationType = ownsAsCustomer
                ? NotificationType.BookingCancelledByCustomer
                : NotificationType.BookingCancelledByProvider;
            await AddNotificationAsync(
                dbContext,
                recipientId,
                booking.Id,
                notificationType,
                "Booking cancelled",
                ownsAsCustomer
                    ? "The customer cancelled the booking."
                    : "The provider cancelled the booking.",
                $"booking-cancelled-{(ownsAsCustomer ? "customer" : "provider")}:{booking.Id}",
                now,
                cancellationToken);

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return TypedResults.Ok(BuildResponse(booking));
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static async Task<BookingResponse> BuildResponseAsync(
        AppDbContext dbContext,
        LocalService.Domain.Bookings.Booking booking,
        CancellationToken cancellationToken)
    {
        await dbContext.Entry(booking)
            .Reference(item => item.ServiceRequest)
            .LoadAsync(cancellationToken);
        await dbContext.Entry(booking.ServiceRequest)
            .Reference(item => item.Category)
            .LoadAsync(cancellationToken);
        await dbContext.Entry(booking.ServiceRequest)
            .Reference(item => item.Service)
            .LoadAsync(cancellationToken);
        await dbContext.Entry(booking)
            .Reference(item => item.Review)
            .LoadAsync(cancellationToken);
        return BuildResponse(booking);
    }

    internal static BookingResponse BuildResponse(
        LocalService.Domain.Bookings.Booking booking)
    {
        var request = booking.ServiceRequest;
        return new BookingResponse(
            booking.Id,
            booking.ServiceRequestId,
            booking.ProviderId,
            booking.Status.ToString(),
            booking.ProviderResponseAt,
            booking.CancellationActor?.ToString(),
            booking.CancellationReason,
            booking.CancelledAt,
            booking.CompletedAt,
            booking.CreatedAt,
            booking.UpdatedAt,
            booking.Review is not null,
            new BookingServiceRequestSummary(
                request.Id,
                request.OriginalDescription,
                request.CategoryId,
                request.Category?.Name,
                request.ServiceId,
                request.Service?.Name,
                request.Status.ToString(),
                request.PreferredDate,
                request.PreferredStartTime,
                request.PreferredEndTime,
                request.TimeZoneId,
                request.Locality,
                request.City,
                request.State,
                request.Country,
                request.PostalCode));
    }

    private static async Task AddNotificationAsync(
        AppDbContext dbContext,
        Guid recipientUserId,
        Guid entityId,
        NotificationType type,
        string title,
        string message,
        string deduplicationKey,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var duplicate = await dbContext.Set<Notification>()
            .AsNoTracking()
            .AnyAsync(notification =>
                notification.RecipientUserId == recipientUserId &&
                notification.DeduplicationKey == deduplicationKey,
                cancellationToken);
        if (duplicate)
        {
            return;
        }

        dbContext.Set<Notification>().Add(new Notification
        {
            Id = Guid.NewGuid(),
            RecipientUserId = recipientUserId,
            Type = type,
            Title = title,
            Message = message,
            RelatedEntityType = "Booking",
            RelatedEntityId = entityId,
            DeduplicationKey = deduplicationKey,
            IsRead = false,
            CreatedAt = now,
            ReadAt = null,
        });
    }

    internal static void ApplyCompletion(
        LocalService.Domain.Bookings.Booking booking,
        DateTimeOffset now)
    {
        booking.Status = BookingStatus.Completed;
        booking.CompletedAt = now;
        booking.UpdatedAt = now;
        booking.ServiceRequest.Status = ServiceRequestStatus.Completed;
        booking.ServiceRequest.UpdatedAt = now;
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
}
