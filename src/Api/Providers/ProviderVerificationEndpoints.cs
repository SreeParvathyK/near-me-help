// <copyright file="ProviderVerificationEndpoints.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using LocalService.Api.Notifications;
using LocalService.Domain.Identity;
using LocalService.Domain.Notifications;
using LocalService.Domain.Providers;
using LocalService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LocalService.Api.Providers;

internal sealed record ProviderVerificationStatusResponse(
    Guid ProviderId,
    string VerificationStatus,
    string? VerificationRemarks,
    Guid? ReviewedBy,
    DateTimeOffset? ReviewedAt,
    DateTimeOffset UpdatedAt);

internal static class ProviderVerificationEndpoints
{
    public static void MapProviderVerification(this WebApplication app)
    {
        app.MapPost("/api/providers/me/verification/resubmit", ResubmitAsync)
            .RequireAuthorization(policy => policy.RequireRole("Provider"))
            .WithName("ResubmitProviderVerification")
            .Produces<ProviderVerificationStatusResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);
    }

    private static async Task<Results<
        Ok<ProviderVerificationStatusResponse>,
        Conflict,
        NotFound,
        UnauthorizedHttpResult>> ResubmitAsync(
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        UserManager<ApplicationUser> userManager,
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
            var profile = await dbContext.Set<ProviderProfile>()
                .FromSqlInterpolated(
                    $"SELECT * FROM \"ProviderProfiles\" WHERE \"UserId\" = {providerId} FOR UPDATE")
                .AsTracking()
                .FirstOrDefaultAsync(cancellationToken);
            if (profile is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.NotFound();
            }

            if (profile.VerificationStatus != ProviderVerificationStatus.MoreInformationRequired)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.Conflict();
            }

            var now = DateTimeOffset.UtcNow;
            profile.VerificationStatus = ProviderVerificationStatus.Pending;
            profile.VerificationRemarks = null;
            profile.ReviewedBy = null;
            profile.ReviewedAt = null;
            profile.UpdatedAt = now;

            await VerificationNotificationHelper.AddAdminNotificationsAsync(
                dbContext,
                userManager,
                providerId,
                NotificationType.ProviderVerificationResubmitted,
                "Provider verification resubmitted",
                "A provider resubmitted verification information.",
                $"provider-verification-resubmitted:{providerId}:{now.Ticks}",
                now,
                cancellationToken);

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return TypedResults.Ok(new ProviderVerificationStatusResponse(
                providerId,
                profile.VerificationStatus.ToString(),
                profile.VerificationRemarks,
                profile.ReviewedBy,
                profile.ReviewedAt,
                profile.UpdatedAt));
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static bool TryGetUserId(ClaimsPrincipal principal, out Guid userId)
    {
        return Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out userId)
            || Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out userId);
    }
}
