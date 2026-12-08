// <copyright file="RequestUnderstandingEndpoints.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Api.Providers;
using LocalService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;

namespace LocalService.Api.AI;

/// <summary>Natural-language request to preview structured service information.</summary>
public sealed record RequestUnderstandingRequest(string? Request);

/// <summary>Validated catalogue match and extracted request details.</summary>
public sealed record RequestUnderstandingResponse(
    bool Matched,
    Guid? CategoryId,
    Guid? ServiceId,
    string? CategoryName,
    string? ServiceName,
    string Problem,
    string? Urgency);

internal sealed record RequestUnderstandingOption(
    string OptionId,
    Guid CategoryId,
    string CategoryName,
    Guid ServiceId,
    string ServiceName);

internal static class RequestUnderstandingEndpoints
{
    public static void MapRequestUnderstanding(this WebApplication app)
    {
        app.MapPost("/api/ai/request-understanding", UnderstandAsync)
            .RequireAuthorization(policy => policy.RequireRole("Customer"))
            .WithName("UnderstandRequest")
            .WithSummary("Preview structured request information")
            .WithDescription(
                "Uses the active catalogue and configured local AI service to identify a category, service, problem and urgency. It does not create a service request.")
            .Produces<RequestUnderstandingResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status502BadGateway)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
    }

    internal static async Task<Results<
        Ok<RequestUnderstandingResponse>,
        BadRequest<IReadOnlyDictionary<string, string[]>>,
        ProblemHttpResult>> UnderstandAsync(
        RequestUnderstandingRequest request,
        IRequestUnderstandingClient client,
        AppDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var text = request.Request?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return TypedResults.BadRequest<IReadOnlyDictionary<string, string[]>>(
                new Dictionary<string, string[]>
                {
                    ["Request"] = ["Request is required."],
                });
        }

        try
        {
            var catalogue = await ServiceEndpoints.LoadActiveCatalogueAsync(
                dbContext,
                cancellationToken);
            var options = catalogue
                .SelectMany(category => category.Services.Select(service =>
                    (Category: category, Service: service)))
                .Select((pair, index) => new RequestUnderstandingOption(
                    $"S{index + 1:D3}",
                    pair.Category.Id,
                    pair.Category.Name,
                    pair.Service.Id,
                    pair.Service.Name))
                .ToArray();

            var result = options.Length == 0
                ? new RequestUnderstandingResponse(
                    false,
                    null,
                    null,
                    null,
                    null,
                    text,
                    null)
                : await client.UnderstandAsync(
                    new RequestUnderstandingRequest(text),
                    options,
                    cancellationToken);
            return TypedResults.Ok(result);
        }
        catch (RequestUnderstandingInvalidResponseException)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status502BadGateway,
                title: "Request understanding returned an invalid response");
        }
        catch (RequestUnderstandingUnavailableException)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Request understanding service unavailable");
        }
    }
}
