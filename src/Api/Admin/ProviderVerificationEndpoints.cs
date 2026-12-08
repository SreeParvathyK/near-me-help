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

namespace LocalService.Api.Admin;

internal sealed record ProviderVerificationListItem(
    Guid ProviderId,
    string FullName,
    string Email,
    string VerificationStatus,
    string? VerificationRemarks,
    Guid? ReviewedBy,
    DateTimeOffset? ReviewedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

internal sealed record ProviderVerificationDetail(
    Guid ProviderId,
    string FullName,
    string Email,
    string? Bio,
    string? Locality,
    string? City,
    string? State,
    string? Country,
    string? PostalCode,
    string VerificationStatus,
    string? VerificationRemarks,
    Guid? ReviewedBy,
    DateTimeOffset? ReviewedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

internal sealed record UpdateProviderVerificationRequest(
    string? Status,
    string? Remarks);

internal static class ProviderVerificationEndpoints
{
    public static void MapAdminProviderVerification(this WebApplication app)
    {
        app.MapGet("/api/admin/provider-verifications", ListAsync)
            .RequireAuthorization(policy => policy.RequireRole("Admin"))
            .WithName("ListProviderVerifications")
            .Produces<IReadOnlyList<ProviderVerificationListItem>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status400BadRequest);

        app.MapGet("/api/admin/provider-verifications/{providerId:guid}", GetAsync)
            .RequireAuthorization(policy => policy.RequireRole("Admin"))
            .WithName("GetProviderVerification")
            .Produces<ProviderVerificationDetail>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        app.MapPut("/api/admin/provider-verifications/{providerId:guid}", UpdateAsync)
            .RequireAuthorization(policy => policy.RequireRole("Admin"))
            .WithName("UpdateProviderVerification")
            .Produces<ProviderVerificationDetail>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);
    }

    private static async Task<Results<
        Ok<IReadOnlyList<ProviderVerificationListItem>>,
        BadRequest<IReadOnlyDictionary<string, string[]>>>> ListAsync(
        string? status,
        AppDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        CancellationToken cancellationToken)
    {
        ProviderVerificationStatus selectedStatus;
        if (string.IsNullOrWhiteSpace(status))
        {
            selectedStatus = ProviderVerificationStatus.Pending;
        }
        else
        {
            var parsedStatus = Enum.GetNames<ProviderVerificationStatus>()
                .FirstOrDefault(name => string.Equals(
                    name,
                    status.Trim(),
                    StringComparison.OrdinalIgnoreCase));
            if (parsedStatus is null)
            {
                return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(
                    new Dictionary<string, string[]>(StringComparer.Ordinal)
                    {
                        ["Status"] =
                            ["Status must be Pending, Approved, Rejected or MoreInformationRequired."],
                    });
            }

            selectedStatus = Enum.Parse<ProviderVerificationStatus>(parsedStatus);
        }

        var profiles = await dbContext.Set<ProviderProfile>()
            .AsNoTracking()
            .Where(profile => profile.VerificationStatus == selectedStatus)
            .OrderByDescending(profile => profile.UpdatedAt)
            .ThenBy(profile => profile.UserId)
            .ToArrayAsync(cancellationToken);

        var responses = new List<ProviderVerificationListItem>(profiles.Length);
        foreach (var profile in profiles)
        {
            var user = await userManager.FindByIdAsync(profile.UserId.ToString());
            if (user is null)
            {
                continue;
            }

            var (fullName, _) = await GetIdentityDetailsAsync(userManager, user);
            responses.Add(new ProviderVerificationListItem(
                profile.UserId,
                fullName,
                user.Email ?? string.Empty,
                profile.VerificationStatus.ToString(),
                profile.VerificationRemarks,
                profile.ReviewedBy,
                profile.ReviewedAt,
                profile.CreatedAt,
                profile.UpdatedAt));
        }

        return TypedResults.Ok<IReadOnlyList<ProviderVerificationListItem>>(responses);
    }

    private static async Task<Results<
        Ok<ProviderVerificationDetail>,
        NotFound>> GetAsync(
        Guid providerId,
        AppDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        CancellationToken cancellationToken)
    {
        var profile = await dbContext.Set<ProviderProfile>()
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.UserId == providerId, cancellationToken);
        if (profile is null)
        {
            return TypedResults.NotFound();
        }

        var user = await userManager.FindByIdAsync(providerId.ToString());
        if (user is null)
        {
            return TypedResults.NotFound();
        }

        var (fullName, email) = await GetIdentityDetailsAsync(userManager, user);
        return TypedResults.Ok(BuildDetail(profile, fullName, email));
    }

    private static async Task<Results<
        Ok<ProviderVerificationDetail>,
        BadRequest<IReadOnlyDictionary<string, string[]>>,
        Conflict,
        NotFound>> UpdateAsync(
        Guid providerId,
        UpdateProviderVerificationRequest request,
        ClaimsPrincipal principal,
        AppDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        CancellationToken cancellationToken)
    {
        var statusName = request.Status?.Trim();
        ProviderVerificationStatus? selectedStatus = null;
        if (!string.IsNullOrEmpty(statusName))
        {
            var matchingName = Enum.GetNames<ProviderVerificationStatus>()
                .FirstOrDefault(name => string.Equals(
                    name,
                    statusName,
                    StringComparison.OrdinalIgnoreCase));
            if (matchingName is not null)
            {
                selectedStatus = Enum.Parse<ProviderVerificationStatus>(matchingName);
            }
        }

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (selectedStatus is null)
        {
            errors["Status"] =
                ["Status must be Approved, Rejected or MoreInformationRequired."];
        }
        else if (selectedStatus == ProviderVerificationStatus.Pending)
        {
            errors["Status"] =
                ["Status must be Approved, Rejected or MoreInformationRequired."];
        }

        var remarks = string.IsNullOrWhiteSpace(request.Remarks)
            ? null
            : request.Remarks.Trim();
        if (remarks is not null && remarks.Length > 2000)
        {
            errors["Remarks"] = ["Remarks must be 2000 characters or fewer."];
        }

        if ((selectedStatus is ProviderVerificationStatus.Rejected or
            ProviderVerificationStatus.MoreInformationRequired) &&
            remarks is null)
        {
            errors["Remarks"] =
                ["Remarks are required for Rejected or MoreInformationRequired status."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(errors);
        }

        if (!TryGetUserId(principal, out var adminId))
        {
            return TypedResults.Conflict();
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

            if (profile.VerificationStatus == ProviderVerificationStatus.Approved ||
                profile.VerificationStatus == ProviderVerificationStatus.Rejected ||
                profile.VerificationStatus != ProviderVerificationStatus.Pending)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.Conflict();
            }

            var now = DateTimeOffset.UtcNow;
            profile.VerificationStatus = selectedStatus!.Value;
            profile.VerificationRemarks = remarks;
            profile.ReviewedBy = adminId;
            profile.ReviewedAt = now;
            profile.UpdatedAt = now;

            NotificationType notificationType;
            string title;
            string message;
            string deduplicationKey;
            if (selectedStatus == ProviderVerificationStatus.Approved)
            {
                notificationType = NotificationType.ProviderVerificationApproved;
                title = "Provider verification approved";
                message = "Your provider profile has been approved.";
                deduplicationKey = $"provider-verification-approved:{providerId}";
            }
            else if (selectedStatus == ProviderVerificationStatus.Rejected)
            {
                notificationType = NotificationType.ProviderVerificationRejected;
                title = "Provider verification rejected";
                message = remarks!;
                deduplicationKey = $"provider-verification-rejected:{providerId}";
            }
            else
            {
                notificationType = NotificationType.ProviderVerificationRequested;
                title = "More information required";
                message = remarks!;
                deduplicationKey = $"provider-verification-more-info:{providerId}";
            }

            await VerificationNotificationHelper.AddProviderNotificationAsync(
                dbContext,
                providerId,
                notificationType,
                title,
                message,
                deduplicationKey,
                now,
                cancellationToken);

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            var user = await userManager.FindByIdAsync(providerId.ToString());
            if (user is null)
            {
                return TypedResults.NotFound();
            }

            var (fullName, email) = await GetIdentityDetailsAsync(userManager, user);
            return TypedResults.Ok(BuildDetail(profile, fullName, email));
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static async Task<(string FullName, string Email)> GetIdentityDetailsAsync(
        UserManager<ApplicationUser> userManager,
        ApplicationUser user)
    {
        var email = user.Email ?? string.Empty;
        var claims = await userManager.GetClaimsAsync(user);
        var fullName = claims.FirstOrDefault(claim => claim.Type == ClaimTypes.Name)?.Value
            ?? email;
        return (fullName, email);
    }

    private static ProviderVerificationDetail BuildDetail(
        ProviderProfile profile,
        string fullName,
        string email) =>
        new(
            profile.UserId,
            fullName,
            email,
            profile.Bio,
            profile.Locality,
            profile.City,
            profile.State,
            profile.Country,
            profile.PostalCode,
            profile.VerificationStatus.ToString(),
            profile.VerificationRemarks,
            profile.ReviewedBy,
            profile.ReviewedAt,
            profile.CreatedAt,
            profile.UpdatedAt);

    private static bool TryGetUserId(ClaimsPrincipal principal, out Guid userId)
    {
        return Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out userId)
            || Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out userId);
    }
}
