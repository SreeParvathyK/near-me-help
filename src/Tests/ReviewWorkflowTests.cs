// <copyright file="ReviewWorkflowTests.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Api.Bookings;
using LocalService.Api.Reviews;
using LocalService.Domain.Bookings;
using LocalService.Domain.Identity;
using LocalService.Domain.Notifications;
using LocalService.Domain.Providers;
using LocalService.Domain.Reviews;
using LocalService.Domain.ServiceRequests;
using LocalService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

namespace LocalService.Tests;

public sealed class ReviewWorkflowTests
{
    // Helper and model-metadata tests
    [Fact]
    public void NormalizeComment_TrimsAndNullsEmptyComments()
    {
        Assert.Null(ReviewEndpoints.NormalizeComment("   "));
        Assert.Equal("Good service", ReviewEndpoints.NormalizeComment("  Good service  "));
    }

    [Fact]
    public void ApplyCompletion_UpdatesBookingAndServiceRequestTogether()
    {
        var now = DateTimeOffset.UtcNow;
        var request = new ServiceRequest
        {
            CustomerId = Guid.NewGuid(),
            OriginalDescription = "Test",
            PreferredDate = DateOnly.FromDateTime(now.UtcDateTime),
            PreferredStartTime = new TimeOnly(9, 0),
            PreferredEndTime = new TimeOnly(10, 0),
            TimeZoneId = "UTC",
            City = "Test City",
            State = "Test State",
            Country = "Test Country",
        };
        var booking = new Booking
        {
            Id = Guid.NewGuid(),
            ServiceRequest = request,
            ProviderId = Guid.NewGuid(),
            Status = BookingStatus.Accepted,
        };

        BookingEndpoints.ApplyCompletion(booking, now);

        Assert.Equal(BookingStatus.Completed, booking.Status);
        Assert.Equal(now, booking.CompletedAt);
        Assert.Equal(ServiceRequestStatus.Completed, request.Status);
        Assert.Equal(now, request.UpdatedAt);
    }

    [Fact]
    public void ReviewModel_UsesUniqueBookingAndRequiredContentConstraints()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var dbContext = new AppDbContext(options);
        var designTimeModel = dbContext.GetService<IDesignTimeModel>().Model;
        var entity = designTimeModel.FindEntityType(typeof(Review))!;

        Assert.Contains(entity.GetIndexes(), index =>
            index.Properties.Single().Name == "BookingId" &&
            index.IsUnique);
        Assert.Contains(entity.GetCheckConstraints(),
            constraint => constraint.Name == "CK_Reviews_Rating_Range");
        Assert.Contains(entity.GetCheckConstraints(),
            constraint => constraint.Name == "CK_Reviews_Rating_Or_Comment_Required");
    }

    [Fact]
    public void BookingResponse_ReportsCompletedBookingWithoutReview()
    {
        var booking = CreateCompletedBooking();

        var response = BookingEndpoints.BuildResponse(booking);

        Assert.Equal(BookingStatus.Completed.ToString(), response.Status);
        Assert.False(response.HasReview);
    }

    [Fact]
    public void BookingResponse_ReportsCompletedBookingWithReview()
    {
        var booking = CreateCompletedBooking();
        booking.Review = new Review
        {
            Id = Guid.NewGuid(),
            BookingId = booking.Id,
            Rating = 5,
            Comment = "Good service",
            Booking = booking,
        };

        var response = BookingEndpoints.BuildResponse(booking);

        Assert.True(response.HasReview);
    }

    [Fact]
    public void ProviderReviews_PaginationDefaultsToOneAndTwenty()
    {
        var method = typeof(ReviewEndpoints)
            .GetMethod("GetProviderReviewsAsync",
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Static)!;
        var parameters = method.GetParameters();

        Assert.Equal(1, parameters.Single(parameter => parameter.Name == "page").DefaultValue);
        Assert.Equal(20, parameters.Single(parameter => parameter.Name == "pageSize").DefaultValue);
    }

    private static Booking CreateCompletedBooking()
    {
        var now = DateTimeOffset.UtcNow;
        var request = new ServiceRequest
        {
            Id = Guid.NewGuid(),
            CustomerId = Guid.NewGuid(),
            OriginalDescription = "Electrical repair",
            PreferredDate = DateOnly.FromDateTime(now.UtcDateTime),
            PreferredStartTime = new TimeOnly(9, 0),
            PreferredEndTime = new TimeOnly(10, 0),
            TimeZoneId = "Asia/Kolkata",
            City = "Kochi",
            State = "Kerala",
            Country = "India",
            Status = ServiceRequestStatus.Completed,
        };
        return new Booking
        {
            Id = Guid.NewGuid(),
            ServiceRequestId = request.Id,
            ServiceRequest = request,
            ProviderId = Guid.NewGuid(),
            Status = BookingStatus.Completed,
            CompletedAt = now,
            CreatedAt = now.AddHours(-1),
            UpdatedAt = now,
        };
    }

    // Focused workflow-helper tests
    [Fact]
    public void TryBuildReview_SuccessfullyCreatesReview()
    {
        var customerId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var request = new ServiceRequest
        {
            CustomerId = customerId,
            OriginalDescription = "Test",
            PreferredDate = DateOnly.FromDateTime(now.UtcDateTime),
            PreferredStartTime = new TimeOnly(9, 0),
            PreferredEndTime = new TimeOnly(10, 0),
            TimeZoneId = "UTC",
            City = "City",
            State = "State",
            Country = "Country",
        };
        var booking = new Booking
        {
            Id = Guid.NewGuid(),
            ProviderId = Guid.NewGuid(),
            Status = BookingStatus.Completed,
            ServiceRequest = request,
        };

        var succeeded = ReviewEndpoints.TryBuildReview(
            booking,
            customerId,
            5,
            "  Excellent work  ",
            now,
            out var review,
            out var failure);

        Assert.True(succeeded);
        Assert.Null(failure);
        Assert.NotNull(review);
        Assert.Equal(booking.Id, review!.BookingId);
        Assert.Equal(5, review.Rating);
        Assert.Equal("Excellent work", review.Comment);
    }

    [Fact]
    public void TryBuildReview_RejectsDifferentCustomer()
    {
        var booking = CreateCompletedBooking(Guid.NewGuid());

        var succeeded = ReviewEndpoints.TryBuildReview(
            booking,
            Guid.NewGuid(),
            4,
            null,
            DateTimeOffset.UtcNow,
            out _,
            out var failure);

        Assert.False(succeeded);
        Assert.Equal("ownership", failure);
    }

    [Fact]
    public void TryBuildReview_RejectsNonCompletedBooking()
    {
        var customerId = Guid.NewGuid();
        var booking = CreateCompletedBooking(customerId);
        booking.Status = BookingStatus.Accepted;

        var succeeded = ReviewEndpoints.TryBuildReview(
            booking,
            customerId,
            null,
            "Good",
            DateTimeOffset.UtcNow,
            out _,
            out var failure);

        Assert.False(succeeded);
        Assert.Equal("not-completed", failure);
    }

    [Fact]
    public void TryBuildReview_RejectsDuplicateReview()
    {
        var customerId = Guid.NewGuid();
        var booking = CreateCompletedBooking(customerId);
        booking.Review = new Review
        {
            Id = Guid.NewGuid(),
            BookingId = booking.Id,
            Rating = 5,
        };

        var succeeded = ReviewEndpoints.TryBuildReview(
            booking,
            customerId,
            5,
            null,
            DateTimeOffset.UtcNow,
            out _,
            out var failure);

        Assert.False(succeeded);
        Assert.Equal("duplicate", failure);
    }

    [Fact]
    public async Task AddNotificationAsync_CreatesProviderReviewNotification()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var dbContext = new AppDbContext(options);
        var providerId = Guid.NewGuid();
        var reviewId = Guid.NewGuid();

        await ReviewEndpoints.AddNotificationAsync(
            dbContext,
            providerId,
            reviewId,
            $"review-submitted:{reviewId}",
            DateTimeOffset.UtcNow,
            CancellationToken.None);
        await dbContext.SaveChangesAsync();

        var notification = Assert.Single(dbContext.Set<Notification>().ToArray());
        Assert.Equal(providerId, notification.RecipientUserId);
        Assert.Equal(NotificationType.ReviewSubmitted, notification.Type);
        Assert.Equal("Review", notification.RelatedEntityType);
        Assert.Equal(reviewId, notification.RelatedEntityId);
    }

    [Fact]
    public void BookingOwnership_IsDeterminedByServiceRequestCustomer()
    {
        var customerId = Guid.NewGuid();
        var request = new ServiceRequest
        {
            CustomerId = customerId,
            OriginalDescription = "Test",
            PreferredDate = DateOnly.FromDateTime(DateTime.UtcNow),
            PreferredStartTime = new TimeOnly(9, 0),
            PreferredEndTime = new TimeOnly(10, 0),
            TimeZoneId = "UTC",
            City = "Test City",
            State = "Test State",
            Country = "Test Country",
        };
        var booking = new Booking
        {
            Id = Guid.NewGuid(),
            ProviderId = Guid.NewGuid(),
            Status = BookingStatus.Completed,
            ServiceRequest = request,
        };

        Assert.Equal(customerId, booking.ServiceRequest.CustomerId);
        Assert.Equal(BookingStatus.Completed, booking.Status);
    }

    [Fact]
    public void ProviderReviewQuery_ReturnsOnlyThatProvidersBookings()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var dbContext = new AppDbContext(options);

        var providerOne = Guid.NewGuid();
        var providerTwo = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var requestOne = new ServiceRequest
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            OriginalDescription = "One",
            PreferredDate = DateOnly.FromDateTime(DateTime.UtcNow),
            PreferredStartTime = new TimeOnly(9, 0),
            PreferredEndTime = new TimeOnly(10, 0),
            TimeZoneId = "UTC",
            City = "City",
            State = "State",
            Country = "Country",
        };
        var bookingOne = new Booking
        {
            Id = Guid.NewGuid(),
            ProviderId = providerOne,
            ServiceRequest = requestOne,
            Status = BookingStatus.Completed,
        };
        var bookingTwo = new Booking
        {
            Id = Guid.NewGuid(),
            ProviderId = providerTwo,
            ServiceRequest = new ServiceRequest
            {
                Id = Guid.NewGuid(),
                CustomerId = Guid.NewGuid(),
                OriginalDescription = "Two",
                PreferredDate = DateOnly.FromDateTime(DateTime.UtcNow),
                PreferredStartTime = new TimeOnly(11, 0),
                PreferredEndTime = new TimeOnly(12, 0),
                TimeZoneId = "UTC",
                City = "City",
                State = "State",
                Country = "Country",
            },
            Status = BookingStatus.Completed,
        };
        dbContext.AddRange(bookingOne, bookingTwo);
        dbContext.Add(new Review
        {
            Id = Guid.NewGuid(),
            BookingId = bookingOne.Id,
            Rating = 5,
        });
        dbContext.Add(new Review
        {
            Id = Guid.NewGuid(),
            BookingId = bookingTwo.Id,
            Rating = 4,
        });
        dbContext.SaveChanges();

        var providerOneReviews = dbContext.Set<Review>()
            .Include(review => review.Booking)
            .Where(review => review.Booking.ProviderId == providerOne)
            .ToArray();

        Assert.Single(providerOneReviews);
        Assert.Equal(5, providerOneReviews[0].Rating);
    }

    private static Booking CreateCompletedBooking(Guid customerId)
    {
        var now = DateTimeOffset.UtcNow;
        var request = new ServiceRequest
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            OriginalDescription = "Test",
            PreferredDate = DateOnly.FromDateTime(now.UtcDateTime),
            PreferredStartTime = new TimeOnly(9, 0),
            PreferredEndTime = new TimeOnly(10, 0),
            TimeZoneId = "UTC",
            City = "City",
            State = "State",
            Country = "Country",
        };

        return new Booking
        {
            Id = Guid.NewGuid(),
            ProviderId = Guid.NewGuid(),
            Status = BookingStatus.Completed,
            ServiceRequest = request,
        };
    }
}
