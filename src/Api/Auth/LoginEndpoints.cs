// <copyright file="LoginEndpoints.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using System.Net.Mail;
using System.Security.Claims;
using LocalService.Domain.Identity;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

namespace LocalService.Api.Auth;

internal sealed record LoginRequest(string Email, string Password);

/// <summary>Safe user details and access token returned after login.</summary>
internal sealed record LoginResponse(
    Guid Id,
    string FullName,
    string Email,
    IReadOnlyList<string> Roles,
    string AccessToken,
    DateTimeOffset ExpiresAt);

internal static class LoginEndpoints
{
    public static void MapLogin(this WebApplication app)
    {
        app.MapPost("/api/auth/login", LoginAsync)
            .AllowAnonymous()
            .WithName("Login")
            .WithSummary("Log in with email and password")
            .WithDescription("Validates credentials and returns a signed access token.")
            .Produces<LoginResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);
    }

    private static async Task<Results<
        Ok<LoginResponse>,
        BadRequest<IReadOnlyDictionary<string, string[]>>,
        UnauthorizedHttpResult>> LoginAsync(
        LoginRequest request,
        UserManager<ApplicationUser> userManager,
        IConfiguration configuration,
        SymmetricSecurityKey signingKey)
    {
        var email = request.Email?.Trim();
        var password = request.Password;
        var validationErrors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (string.IsNullOrWhiteSpace(email))
        {
            validationErrors["Email"] = ["Email is required."];
        }
        else if (email.Length > 256 || !MailAddress.TryCreate(email, out _))
        {
            validationErrors["Email"] = ["Email must be a valid email address."];
        }

        if (string.IsNullOrEmpty(password))
        {
            validationErrors["Password"] = ["Password is required."];
        }
        else if (password.Length > 128)
        {
            validationErrors["Password"] = ["Password must be 128 characters or fewer."];
        }

        if (validationErrors.Count > 0)
        {
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(validationErrors);
        }

        var user = await userManager.FindByEmailAsync(email!);
        if (user is null || await userManager.IsLockedOutAsync(user))
        {
            return TypedResults.Unauthorized();
        }

        if (!await userManager.CheckPasswordAsync(user, password!))
        {
            await userManager.AccessFailedAsync(user);
            return TypedResults.Unauthorized();
        }

        await userManager.ResetAccessFailedCountAsync(user);

        var roles = (await userManager.GetRolesAsync(user)).ToArray();
        var claims = await userManager.GetClaimsAsync(user);
        var userEmail = user.Email ?? email!;
        var fullName = claims.FirstOrDefault(claim => claim.Type == ClaimTypes.Name)?.Value
            ?? userEmail;

        var (accessToken, expiresAt) = AccessTokenFactory.Create(
            configuration,
            signingKey,
            user.Id,
            userEmail,
            fullName,
            roles);

        return TypedResults.Ok(new LoginResponse(
            user.Id,
            fullName,
            userEmail,
            roles,
            accessToken,
            expiresAt));
    }
}
