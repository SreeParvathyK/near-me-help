// <copyright file="NotificationEndpoints.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using LocalService.Domain.Notifications;
using LocalService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace LocalService.Api.Notifications;

internal sealed record NotificationResponse(
    Guid Id,
    string Type,
    string Title,
    string Message,
    string? RelatedEntityType,
    Guid? RelatedEntityId,
    bool IsRead,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReadAt);

internal sealed record NotificationPage(
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<NotificationResponse> Items);

internal sealed record MarkAllNotificationsReadResponse(
    int UpdatedCount);

internal sealed record UnreadNotificationCountResponse(
    int UnreadCount);

internal static class NotificationEndpoints
{
    public static void MapNotifications(this WebApplication app)
    {
        app.MapGet("/api/notifications/me", GetMyNotificationsAsync)
            .RequireAuthorization()
            .WithName("GetMyNotifications")
            .Produces<NotificationPage>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);

        app.MapPut("/api/notifications/{notificationId:guid}/read", MarkReadAsync)
            .RequireAuthorization()
            .WithName("MarkNotificationRead")
            .Produces<NotificationResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status404NotFound);

        app.MapPut("/api/notifications/me/read-all", MarkAllReadAsync)
            .RequireAuthorization()
            .WithName("MarkAllNotificationsRead")
            .Produces<MarkAllNotificationsReadResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);

        app.MapGet("/api/notifications/me/unread-count", GetUnreadCountAsync)
            .RequireAuthorization()
            .WithName("GetUnreadNotificationCount")
            .Produces<UnreadNotificationCountResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);
    }

    private static async Task<Results<
        Ok<NotificationPage>,
        BadRequest<IReadOnlyDictionary<string, string[]>>,
        UnauthorizedHttpResult>> GetMyNotificationsAsync(
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = 20,
        string? workspace = null)
    {
        if (!TryGetUserId(principal, out var userId))
        {
            return TypedResults.Unauthorized();
        }

        var errors = ValidatePagination(page, pageSize);
        if (errors.Count > 0)
        {
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(errors);
        }

        if (!IsValidWorkspace(workspace))
        {
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(
                new Dictionary<string, string[]>
                {
                    ["Workspace"] =
                        ["Workspace must be customer, provider or admin when supplied."],
                });
        }

        var query = dbContext.Set<Notification>()
            .AsNoTracking()
            .Where(notification => notification.RecipientUserId == userId);
        query = FilterForWorkspace(query, workspace);

        query = query
            .OrderByDescending(notification => notification.CreatedAt)
            .ThenByDescending(notification => notification.Id);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(notification => new NotificationResponse(
                notification.Id,
                notification.Type.ToString(),
                notification.Title,
                notification.Message,
                notification.RelatedEntityType,
                notification.RelatedEntityId,
                notification.IsRead,
                notification.CreatedAt,
                notification.ReadAt))
            .ToArrayAsync(cancellationToken);

        return TypedResults.Ok(new NotificationPage(
            page,
            pageSize,
            totalCount,
            items));
    }

    private static async Task<Results<
        Ok<NotificationResponse>,
        NotFound,
        UnauthorizedHttpResult>> MarkReadAsync(
        Guid notificationId,
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(principal, out var userId))
        {
            return TypedResults.Unauthorized();
        }

        var notification = await MarkReadForUserAsync(
            dbContext,
            notificationId,
            userId,
            DateTimeOffset.UtcNow,
            cancellationToken);
        if (notification is null)
        {
            return TypedResults.NotFound();
        }

        return TypedResults.Ok(ToResponse(notification));
    }

    private static async Task<Results<
        Ok<MarkAllNotificationsReadResponse>,
        BadRequest<IReadOnlyDictionary<string, string[]>>,
        UnauthorizedHttpResult>> MarkAllReadAsync(
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        CancellationToken cancellationToken,
        string? workspace = null)
    {
        if (!TryGetUserId(principal, out var userId))
        {
            return TypedResults.Unauthorized();
        }

        if (!IsValidWorkspace(workspace))
        {
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(
                new Dictionary<string, string[]>
                {
                    ["Workspace"] =
                        ["Workspace must be customer, provider or admin when supplied."],
                });
        }

        var updatedCount = await MarkAllReadForUserAsync(
            dbContext,
            userId,
            DateTimeOffset.UtcNow,
            cancellationToken,
            workspace);

        return TypedResults.Ok(new MarkAllNotificationsReadResponse(updatedCount));
    }

    internal static IReadOnlyDictionary<string, string[]> ValidatePagination(
        int page,
        int pageSize)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (page < 1)
        {
            errors["Page"] = ["Page must be at least 1."];
        }
        if (pageSize is < 1 or > 50)
        {
            errors["PageSize"] = ["PageSize must be between 1 and 50."];
        }
        return errors;
    }

    private static async Task<Results<
        Ok<UnreadNotificationCountResponse>,
        BadRequest<IReadOnlyDictionary<string, string[]>>,
        UnauthorizedHttpResult>> GetUnreadCountAsync(
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        CancellationToken cancellationToken,
        string? workspace = null)
    {
        if (!TryGetUserId(principal, out var userId))
        {
            return TypedResults.Unauthorized();
        }

        if (!IsValidWorkspace(workspace))
        {
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(
                new Dictionary<string, string[]>
                {
                    ["Workspace"] =
                        ["Workspace must be customer, provider or admin when supplied."],
                });
        }

        var unreadCount = await CountUnreadForUserAsync(
            dbContext,
            userId,
            cancellationToken,
            workspace);
        return TypedResults.Ok(new UnreadNotificationCountResponse(unreadCount));
    }

    internal static async Task<Notification?> MarkReadForUserAsync(
        AppDbContext dbContext,
        Guid notificationId,
        Guid userId,
        DateTimeOffset readAt,
        CancellationToken cancellationToken)
    {
        var notification = await dbContext.Set<Notification>()
            .FirstOrDefaultAsync(item =>
                item.Id == notificationId &&
                item.RecipientUserId == userId,
                cancellationToken);
        if (notification is null)
        {
            return null;
        }

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAt = readAt;
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return notification;
    }

    internal static async Task<int> MarkAllReadForUserAsync(
        AppDbContext dbContext,
        Guid userId,
        DateTimeOffset readAt,
        CancellationToken cancellationToken,
        string? workspace = null)
    {
        var query = dbContext.Set<Notification>()
            .Where(notification =>
                notification.RecipientUserId == userId &&
                !notification.IsRead);
        query = FilterForWorkspace(query, workspace);
        var unread = await query.ToArrayAsync(cancellationToken);

        foreach (var notification in unread)
        {
            notification.IsRead = true;
            notification.ReadAt = readAt;
        }

        if (unread.Length > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return unread.Length;
    }

    internal static Task<int> CountUnreadForUserAsync(
        AppDbContext dbContext,
        Guid userId,
        CancellationToken cancellationToken,
        string? workspace = null)
    {
        var query = dbContext.Set<Notification>()
            .Where(notification =>
                notification.RecipientUserId == userId &&
                !notification.IsRead);
        query = FilterForWorkspace(query, workspace);
        return query.CountAsync(cancellationToken);
    }

    internal static bool IsValidWorkspace(string? workspace) =>
        string.IsNullOrWhiteSpace(workspace) ||
        workspace.Trim().ToLowerInvariant() is "customer" or "provider" or "admin";

    internal static IQueryable<Notification> FilterForWorkspace(
        IQueryable<Notification> query,
        string? workspace) =>
        workspace?.Trim().ToLowerInvariant() switch
        {
            "customer" => query.Where(notification =>
                notification.Type == NotificationType.BookingAccepted ||
                notification.Type == NotificationType.BookingRejected ||
                notification.Type == NotificationType.BookingCancelledByProvider ||
                notification.Type == NotificationType.BookingCompleted),
            "provider" => query.Where(notification =>
                notification.Type == NotificationType.NewBookingRequest ||
                notification.Type == NotificationType.BookingCancelledByCustomer ||
                notification.Type == NotificationType.ReviewSubmitted ||
                notification.Type == NotificationType.ReviewUpdated ||
                notification.Type == NotificationType.ProviderVerificationApproved ||
                notification.Type == NotificationType.ProviderVerificationRejected ||
                (notification.Type == NotificationType.ProviderVerificationRequested &&
                 notification.RelatedEntityId == notification.RecipientUserId)),
            "admin" => query.Where(notification =>
                notification.Type == NotificationType.ProviderVerificationResubmitted ||
                (notification.Type == NotificationType.ProviderVerificationRequested &&
                 notification.RelatedEntityId != notification.RecipientUserId)),
            _ => query,
        };

    internal static bool TryGetUserId(ClaimsPrincipal principal, out Guid userId)
    {
        return Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out userId)
            || Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out userId);
    }

    internal static NotificationResponse ToResponse(Notification notification) =>
        new(
            notification.Id,
            notification.Type.ToString(),
            notification.Title,
            notification.Message,
            notification.RelatedEntityType,
            notification.RelatedEntityId,
            notification.IsRead,
            notification.CreatedAt,
            notification.ReadAt);
}
