// <copyright file="RequestUnderstandingClient.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using LocalService.Domain.ServiceRequests;

namespace LocalService.Api.AI;

internal sealed record PythonRequestUnderstandingRequest(
    string Request,
    IReadOnlyList<PythonRequestUnderstandingOption> Options,
    IReadOnlyList<string> UrgencyOptions);

internal sealed record PythonRequestUnderstandingOption(
    string OptionId,
    string CategoryName,
    string ServiceName);

internal sealed record PythonRequestUnderstandingResponse(
    [property: JsonRequired] bool? Matched,
    [property: JsonRequired] string? OptionId,
    [property: JsonRequired] string? Problem,
    [property: JsonRequired] string? Urgency);

internal interface IRequestUnderstandingClient
{
    Task<RequestUnderstandingResponse> UnderstandAsync(
        RequestUnderstandingRequest request,
        IReadOnlyList<RequestUnderstandingOption> options,
        CancellationToken cancellationToken);
}

internal sealed class RequestUnderstandingUnavailableException(
    string message,
    Exception? innerException = null) : Exception(message, innerException);

internal sealed class RequestUnderstandingInvalidResponseException(
    string message,
    Exception? innerException = null) : Exception(message, innerException);

internal sealed class RequestUnderstandingClient(HttpClient httpClient)
    : IRequestUnderstandingClient
{
    private static readonly string[] UrgencyOptions =
        Enum.GetNames<ServiceRequestUrgency>();

    public async Task<RequestUnderstandingResponse> UnderstandAsync(
        RequestUnderstandingRequest request,
        IReadOnlyList<RequestUnderstandingOption> options,
        CancellationToken cancellationToken)
    {
        using var response = await SendAsync(request, options, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            if ((int)response.StatusCode >= 500 ||
                response.StatusCode == HttpStatusCode.RequestTimeout)
            {
                throw new RequestUnderstandingUnavailableException(
                    "The request-understanding service is unavailable.");
            }

            throw new RequestUnderstandingInvalidResponseException(
                "The request-understanding service returned an invalid response.");
        }

        PythonRequestUnderstandingResponse? result;
        try
        {
            result = await response.Content.ReadFromJsonAsync<
                PythonRequestUnderstandingResponse>(cancellationToken);
        }
        catch (JsonException exception)
        {
            throw new RequestUnderstandingInvalidResponseException(
                "The request-understanding service returned malformed JSON.",
                exception);
        }
        catch (NotSupportedException exception)
        {
            throw new RequestUnderstandingInvalidResponseException(
                "The request-understanding response could not be decoded.",
                exception);
        }

        if (result is null ||
            result.Matched is null ||
            string.IsNullOrWhiteSpace(result.Problem))
        {
            throw new RequestUnderstandingInvalidResponseException(
                "The request-understanding service returned incomplete data.");
        }

        var urgency = ValidateUrgency(result.Urgency);
        if (!result.Matched.Value)
        {
            if (result.OptionId is not null)
            {
                throw new RequestUnderstandingInvalidResponseException(
                    "An unmatched response cannot contain an option ID.");
            }

            return new RequestUnderstandingResponse(
                false,
                null,
                null,
                null,
                null,
                result.Problem.Trim(),
                urgency);
        }

        var option = options.FirstOrDefault(item =>
            string.Equals(
                item.OptionId,
                result.OptionId,
                StringComparison.Ordinal));
        if (option is null)
        {
            throw new RequestUnderstandingInvalidResponseException(
                "The request-understanding service returned an unknown option ID.");
        }

        return new RequestUnderstandingResponse(
            true,
            option.CategoryId,
            option.ServiceId,
            option.CategoryName,
            option.ServiceName,
            result.Problem.Trim(),
            urgency);
    }

    private static string? ValidateUrgency(string? urgency)
    {
        if (string.IsNullOrWhiteSpace(urgency))
        {
            return null;
        }

        var matched = UrgencyOptions.FirstOrDefault(value =>
            string.Equals(
                value,
                urgency.Trim(),
                StringComparison.OrdinalIgnoreCase));
        return matched ?? throw new RequestUnderstandingInvalidResponseException(
            "The request-understanding service returned an unsupported urgency.");
    }

    private async Task<HttpResponseMessage> SendAsync(
        RequestUnderstandingRequest request,
        IReadOnlyList<RequestUnderstandingOption> options,
        CancellationToken cancellationToken)
    {
        try
        {
            return await httpClient.PostAsJsonAsync(
                "api/ai/request-understanding",
                new PythonRequestUnderstandingRequest(
                    request.Request!,
                    options.Select(option => new PythonRequestUnderstandingOption(
                        option.OptionId,
                        option.CategoryName,
                        option.ServiceName)).ToArray(),
                    UrgencyOptions),
                cancellationToken);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new RequestUnderstandingUnavailableException(
                "The request-understanding service timed out.");
        }
        catch (HttpRequestException exception)
        {
            throw new RequestUnderstandingUnavailableException(
                "The request-understanding service is unavailable.",
                exception);
        }
    }
}
