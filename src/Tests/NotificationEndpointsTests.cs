// <copyright file="NotificationEndpointsTests.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using System.Reflection;
using LocalService.Api.Notifications;
using LocalService.Domain.Notifications;
using LocalService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LocalService.Tests;

public sealed class NotificationEndpointsTests
{
    [Fact]
    public void PaginationDefaultsAreOneAndTwenty()
    {
        var method = typeof(NotificationEndpoints).GetMethod(
            "GetMyNotificationsAsync",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        var parameters = method.GetParameters();

        Assert.Equal(1, parameters.Single(parameter => parameter.Name == "page").DefaultValue);
        Assert.Equal(20, parameters.Single(parameter => parameter.Name == "pageSize").DefaultValue);
    }

    [Fact]
    public void PaginationValidationRejectsInvalidValues()
    {
        var errors = NotificationEndpoints.ValidatePagination(0, 51);

        Assert.Contains("Page", errors.Keys);
        Assert.Contains("PageSize", errors.Keys);
    }

    [Fact]
    public async Task MarkReadIsIsolatedByRecipientUser()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var dbContext = new AppDbContext(options);
        var ownerId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var owned = CreateNotification(ownerId);
        dbContext.Add(owned);
        await dbContext.SaveChangesAsync();

        var foundForOwner = await NotificationEndpoints.MarkReadForUserAsync(
            dbContext,
            owned.Id,
            ownerId,
            DateTimeOffset.UtcNow,
            CancellationToken.None);
        var foundForOther = await NotificationEndpoints.MarkReadForUserAsync(
            dbContext,
            owned.Id,
            otherUserId,
            DateTimeOffset.UtcNow,
            CancellationToken.None);

        Assert.NotNull(foundForOwner);
        Assert.Null(foundForOther);
        Assert.True(owned.IsRead);
    }

    [Fact]
    public async Task MarkReadIsIdempotent()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var dbContext = new AppDbContext(options);
        var userId = Guid.NewGuid();
        var notification = CreateNotification(userId);
        dbContext.Add(notification);
        await dbContext.SaveChangesAsync();
        var firstReadAt = DateTimeOffset.UtcNow.AddMinutes(-1);

        await NotificationEndpoints.MarkReadForUserAsync(
            dbContext,
            notification.Id,
            userId,
            firstReadAt,
            CancellationToken.None);
        var secondReadAt = firstReadAt.AddHours(1);
        var repeated = await NotificationEndpoints.MarkReadForUserAsync(
            dbContext,
            notification.Id,
            userId,
            secondReadAt,
            CancellationToken.None);

        Assert.NotNull(repeated);
        Assert.Equal(firstReadAt, repeated!.ReadAt);
    }

    [Fact]
    public async Task MarkAllAffectsOnlyCurrentUsersUnreadNotifications()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var dbContext = new AppDbContext(options);
        var userId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var ownUnread = CreateNotification(userId);
        var ownRead = CreateNotification(userId);
        ownRead.IsRead = true;
        ownRead.ReadAt = DateTimeOffset.UtcNow.AddMinutes(-30);
        var otherUnread = CreateNotification(otherUserId);
        dbContext.AddRange(ownUnread, ownRead, otherUnread);
        await dbContext.SaveChangesAsync();

        var updated = await NotificationEndpoints.MarkAllReadForUserAsync(
            dbContext,
            userId,
            DateTimeOffset.UtcNow,
            CancellationToken.None);

        Assert.Equal(1, updated);
        Assert.True(ownUnread.IsRead);
        Assert.NotNull(ownUnread.ReadAt);
        Assert.True(ownRead.IsRead);
        Assert.False(otherUnread.IsRead);
        Assert.Null(otherUnread.ReadAt);
    }

    [Fact]
    public async Task UnreadCountIsLimitedToCurrentUser()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var dbContext = new AppDbContext(options);
        var userId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var ownUnread = CreateNotification(userId);
        var ownRead = CreateNotification(userId);
        ownRead.IsRead = true;
        ownRead.ReadAt = DateTimeOffset.UtcNow;
        dbContext.AddRange(
            ownUnread,
            ownRead,
            CreateNotification(otherUserId),
            CreateNotification(otherUserId));
        await dbContext.SaveChangesAsync();

        var count = await NotificationEndpoints.CountUnreadForUserAsync(
            dbContext,
            userId,
            CancellationToken.None);

        Assert.Equal(1, count);
    }

    [Fact]
    public async Task WorkspaceFilteringSeparatesAdminCustomerAndProviderNotifications()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var dbContext = new AppDbContext(options);
        var userId = Guid.NewGuid();
        var adminNotification = CreateNotification(
            userId,
            NotificationType.ProviderVerificationRequested);
        var customerNotification = CreateNotification(
            userId,
            NotificationType.BookingCompleted);
        var providerNotification = CreateNotification(
            userId,
            NotificationType.NewBookingRequest);
        var providerInformationRequest = CreateNotification(
            userId,
            NotificationType.ProviderVerificationRequested);
        providerInformationRequest.RelatedEntityId = userId;
        dbContext.AddRange(
            adminNotification,
            customerNotification,
            providerNotification,
            providerInformationRequest);
        await dbContext.SaveChangesAsync();

        var adminCount = await NotificationEndpoints.CountUnreadForUserAsync(
            dbContext,
            userId,
            CancellationToken.None,
            "admin");
        var customerCount = await NotificationEndpoints.CountUnreadForUserAsync(
            dbContext,
            userId,
            CancellationToken.None,
            "customer");
        var providerCount = await NotificationEndpoints.CountUnreadForUserAsync(
            dbContext,
            userId,
            CancellationToken.None,
            "provider");

        Assert.Equal(1, adminCount);
        Assert.Equal(1, customerCount);
        Assert.Equal(2, providerCount);
    }

    [Fact]
    public async Task MarkAllForWorkspaceLeavesOtherWorkspaceNotificationsUnread()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var dbContext = new AppDbContext(options);
        var userId = Guid.NewGuid();
        var adminNotification = CreateNotification(
            userId,
            NotificationType.ProviderVerificationRequested);
        var customerNotification = CreateNotification(
            userId,
            NotificationType.BookingAccepted);
        dbContext.AddRange(adminNotification, customerNotification);
        await dbContext.SaveChangesAsync();

        var updated = await NotificationEndpoints.MarkAllReadForUserAsync(
            dbContext,
            userId,
            DateTimeOffset.UtcNow,
            CancellationToken.None,
            "admin");

        Assert.Equal(1, updated);
        Assert.True(adminNotification.IsRead);
        Assert.False(customerNotification.IsRead);
    }

    private static Notification CreateNotification(
        Guid recipientUserId,
        NotificationType type = NotificationType.ReviewSubmitted) =>
        new()
        {
            Id = Guid.NewGuid(),
            RecipientUserId = recipientUserId,
            Type = type,
            Title = "Review submitted",
            Message = "A customer submitted a review.",
            RelatedEntityType = "Review",
            RelatedEntityId = Guid.NewGuid(),
            IsRead = false,
            CreatedAt = DateTimeOffset.UtcNow,
            ReadAt = null,
        };
}
