// <copyright file="ReviewEndpoints.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using LocalService.Domain.Bookings;
using LocalService.Domain.Notifications;
using LocalService.Domain.Providers;
using LocalService.Domain.Reviews;
using LocalService.Domain.ServiceRequests;
using LocalService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LocalService.Api.Reviews;

internal sealed record CreateReviewRequest(int? Rating, string? Comment);

internal sealed record ReviewResponse(
    Guid Id,
    Guid BookingId,
    int? Rating,
    string? Comment,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

internal sealed record ProviderReviewPage(
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<ReviewResponse> Items);

internal static class ReviewEndpoints
{
    public static void MapReviews(this WebApplication app)
    {
        app.MapPost("/api/bookings/{bookingId:guid}/review", CreateAsync)
            .RequireAuthorization(policy => policy.RequireRole("Customer"))
            .WithName("CreateBookingReview")
            .Produces<ReviewResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        app.MapGet("/api/providers/{providerId:guid}/reviews", GetProviderReviewsAsync)
            .AllowAnonymous()
            .WithName("GetProviderReviews")
            .Produces<ProviderReviewPage>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<Results<
        Created<ReviewResponse>,
        BadRequest<IReadOnlyDictionary<string, string[]>>,
        Conflict,
        NotFound,
        ProblemHttpResult,
        UnauthorizedHttpResult>> CreateAsync(
        Guid bookingId,
        CreateReviewRequest request,
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(principal, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        var errors = ValidateReviewInput(request.Rating, request.Comment);
        var comment = NormalizeComment(request.Comment);

        if (errors.Count > 0)
        {
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(errors);
        }

        await using var transaction = await dbContext.Database
            .BeginTransactionAsync(cancellationToken);
        try
        {
            var booking = await dbContext.Set<Booking>()
                .Include(item => item.ServiceRequest)
                .Include(item => item.Review)
                .FirstOrDefaultAsync(item => item.Id == bookingId, cancellationToken);

            if (booking is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.NotFound();
            }

            if (booking.ServiceRequest.CustomerId != customerId)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.Problem(
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "Booking is not owned by the authenticated customer");
            }

            if (booking.Status != BookingStatus.Completed)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.Conflict();
            }

            if (booking.Review is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.Conflict();
            }

            var now = DateTimeOffset.UtcNow;
            var review = new Review
            {
                Id = Guid.NewGuid(),
                BookingId = bookingId,
                Rating = request.Rating,
                Comment = comment,
                CreatedAt = now,
                UpdatedAt = now,
            };
            dbContext.Set<Review>().Add(review);

            await AddNotificationAsync(
                dbContext,
                booking.ProviderId,
                review.Id,
                $"review-submitted:{bookingId}",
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
            return TypedResults.Created(
                (string?)null,
                new ReviewResponse(
                    review.Id,
                    review.BookingId,
                    review.Rating,
                    review.Comment,
                    review.CreatedAt,
                    review.UpdatedAt));
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static async Task<Results<
        Ok<ProviderReviewPage>,
        BadRequest<IReadOnlyDictionary<string, string[]>>,
        NotFound>> GetProviderReviewsAsync(
        Guid providerId,
        AppDbContext dbContext,
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = 20)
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
        if (errors.Count > 0)
        {
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(errors);
        }

        var providerExists = await dbContext.Set<ProviderProfile>()
            .AsNoTracking()
            .AnyAsync(profile => profile.UserId == providerId, cancellationToken);
        if (!providerExists)
        {
            return TypedResults.NotFound();
        }

        var query = dbContext.Set<Review>()
            .AsNoTracking()
            .Include(review => review.Booking)
            .Where(review => review.Booking.ProviderId == providerId)
            .OrderByDescending(review => review.CreatedAt)
            .ThenBy(review => review.Id);

        var totalCount = await query.CountAsync(cancellationToken);
        var reviews = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(review => new ReviewResponse(
                review.Id,
                review.BookingId,
                review.Rating,
                review.Comment,
                review.CreatedAt,
                review.UpdatedAt))
            .ToArrayAsync(cancellationToken);

        return TypedResults.Ok(new ProviderReviewPage(
            page,
            pageSize,
            totalCount,
            reviews));
    }

    internal static string? NormalizeComment(string? comment)
    {
        var trimmed = comment?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    internal static IReadOnlyDictionary<string, string[]> ValidateReviewInput(
        int? rating,
        string? comment)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var normalizedComment = NormalizeComment(comment);

        if (rating is < 1 or > 5)
        {
            errors["Rating"] = ["Rating must be between 1 and 5."];
        }

        if (rating is null && normalizedComment is null)
        {
            errors["Review"] =
                ["At least one of Rating or Comment must be provided."];
        }

        if (normalizedComment is not null && normalizedComment.Length > 2000)
        {
            errors["Comment"] = ["Comment must be 2000 characters or fewer."];
        }

        return errors;
    }

    internal static bool TryBuildReview(
        Booking booking,
        Guid customerId,
        int? rating,
        string? comment,
        DateTimeOffset now,
        out Review? review,
        out string? failure)
    {
        review = null;
        if (booking.ServiceRequest.CustomerId != customerId)
        {
            failure = "ownership";
            return false;
        }

        if (booking.Status != BookingStatus.Completed)
        {
            failure = "not-completed";
            return false;
        }

        if (booking.Review is not null)
        {
            failure = "duplicate";
            return false;
        }

        if (ValidateReviewInput(rating, comment).Count > 0)
        {
            failure = "validation";
            return false;
        }

        review = new Review
        {
            Id = Guid.NewGuid(),
            BookingId = booking.Id,
            Rating = rating,
            Comment = NormalizeComment(comment),
            CreatedAt = now,
            UpdatedAt = now,
        };
        failure = null;
        return true;
    }

    internal static async Task AddNotificationAsync(
        AppDbContext dbContext,
        Guid providerId,
        Guid reviewId,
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
            Type = NotificationType.ReviewSubmitted,
            Title = "Review submitted",
            Message = "A customer submitted a review.",
            RelatedEntityType = "Review",
            RelatedEntityId = reviewId,
            DeduplicationKey = deduplicationKey,
            IsRead = false,
            CreatedAt = now,
            ReadAt = null,
        });
    }

    private static bool TryGetUserId(ClaimsPrincipal principal, out Guid userId)
    {
        return Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out userId)
            || Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out userId);
    }
}
