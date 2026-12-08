// <copyright file="VerificationNotificationHelper.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Domain.Notifications;
using LocalService.Domain.Identity;
using LocalService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LocalService.Api.Notifications;

internal static class VerificationNotificationHelper
{
    public static async Task AddAdminNotificationsAsync(
        AppDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        Guid providerId,
        NotificationType type,
        string title,
        string message,
        string deduplicationKey,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var admins = await userManager.GetUsersInRoleAsync("Admin");
        foreach (var admin in admins)
        {
            var duplicate = await dbContext.Set<Notification>()
                .AsNoTracking()
                .AnyAsync(notification =>
                    notification.RecipientUserId == admin.Id &&
                    notification.DeduplicationKey == deduplicationKey,
                    cancellationToken);
            if (duplicate)
            {
                continue;
            }

            dbContext.Set<Notification>().Add(new Notification
            {
                Id = Guid.NewGuid(),
                RecipientUserId = admin.Id,
                Type = type,
                Title = title,
                Message = message,
                RelatedEntityType = "ProviderProfile",
                RelatedEntityId = providerId,
                DeduplicationKey = deduplicationKey,
                IsRead = false,
                CreatedAt = now,
                ReadAt = null,
            });
        }
    }

    public static async Task AddProviderNotificationAsync(
        AppDbContext dbContext,
        Guid providerId,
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
                notification.RecipientUserId == providerId &&
                notification.DeduplicationKey == deduplicationKey,
                cancellationToken);
        if (duplicate)
        {
            return;
        }

        dbContext.Set<Notification>().Add(new Notification
        {
            Id = Guid.NewGuid(),
            RecipientUserId = providerId,
            Type = type,
            Title = title,
            Message = message,
            RelatedEntityType = "ProviderProfile",
            RelatedEntityId = providerId,
            DeduplicationKey = deduplicationKey,
            IsRead = false,
            CreatedAt = now,
            ReadAt = null,
        });
    }
}
