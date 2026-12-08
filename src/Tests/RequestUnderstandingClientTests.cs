// <copyright file="RequestUnderstandingClientTests.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using System.Net;
using System.Text;
using LocalService.Api.AI;
using LocalService.Domain.Services;
using LocalService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LocalService.Tests;

public sealed class RequestUnderstandingClientTests
{
    private static readonly Guid CategoryId =
        Guid.Parse("00000000-0000-0000-0000-000000000101");
    private static readonly Guid ServiceId =
        Guid.Parse("00000000-0000-0000-0000-000000000201");

    [Fact]
    public async Task UnderstandAsync_MapsValidOptionToDatabaseCatalogue()
    {
        using var client = CreateClient("""
            {
              "matched": true,
              "optionId": "S001",
              "categoryName": "Invented category",
              "serviceName": "Invented service",
              "problem": "Kitchen tap is leaking.",
              "urgency": "High"
            }
            """, HttpStatusCode.OK);
        var gateway = new RequestUnderstandingClient(client);

        var result = await gateway.UnderstandAsync(
            new RequestUnderstandingRequest("The kitchen tap is leaking"),
            ValidOptions(),
            CancellationToken.None);

        Assert.True(result.Matched);
        Assert.Equal(CategoryId, result.CategoryId);
        Assert.Equal(ServiceId, result.ServiceId);
        Assert.Equal("Home Maintenance", result.CategoryName);
        Assert.Equal("Kitchen Faucet Repair", result.ServiceName);
        Assert.Equal("High", result.Urgency);
    }

    [Fact]
    public async Task UnderstandAsync_SendsTemporaryIdsAndAllowedUrgencies()
    {
        using var handler = new StubHttpMessageHandler(
            """{"matched":false,"optionId":null,"problem":"General help","urgency":null}""",
            HttpStatusCode.OK);
        using var client = CreateClient(handler);
        var gateway = new RequestUnderstandingClient(client);

        await gateway.UnderstandAsync(
            new RequestUnderstandingRequest("I need help"),
            ValidOptions(),
            CancellationToken.None);

        Assert.Contains("\"optionId\":\"S001\"", handler.RequestBody);
        Assert.Contains("\"categoryName\":\"Home Maintenance\"", handler.RequestBody);
        Assert.Contains("\"serviceName\":\"Kitchen Faucet Repair\"", handler.RequestBody);
        Assert.Contains(
            "\"urgencyOptions\":[\"Low\",\"Medium\",\"High\",\"Emergency\"]",
            handler.RequestBody);
        Assert.DoesNotContain(CategoryId.ToString(), handler.RequestBody);
        Assert.DoesNotContain(ServiceId.ToString(), handler.RequestBody);
    }

    [Fact]
    public async Task UnderstandAsync_HandlesValidNoMatch()
    {
        using var client = CreateClient(
            """{"matched":false,"optionId":null,"problem":"Unknown service need","urgency":null}""",
            HttpStatusCode.OK);
        var gateway = new RequestUnderstandingClient(client);

        var result = await gateway.UnderstandAsync(
            new RequestUnderstandingRequest("An unusual request"),
            ValidOptions(),
            CancellationToken.None);

        Assert.False(result.Matched);
        Assert.Null(result.CategoryId);
        Assert.Null(result.ServiceId);
        Assert.Null(result.CategoryName);
        Assert.Null(result.ServiceName);
        Assert.Null(result.Urgency);
    }

    [Fact]
    public async Task UnderstandAsync_RejectsUnknownOptionId()
    {
        using var client = CreateClient(
            """{"matched":true,"optionId":"S999","problem":"Leak","urgency":"High"}""",
            HttpStatusCode.OK);
        var gateway = new RequestUnderstandingClient(client);

        await Assert.ThrowsAsync<RequestUnderstandingInvalidResponseException>(() =>
            gateway.UnderstandAsync(
                new RequestUnderstandingRequest("Repair a tap"),
                ValidOptions(),
                CancellationToken.None));
    }

    [Fact]
    public async Task UnderstandAsync_RejectsInvalidUrgency()
    {
        using var client = CreateClient(
            """{"matched":true,"optionId":"S001","problem":"Leak","urgency":"Urgent"}""",
            HttpStatusCode.OK);
        var gateway = new RequestUnderstandingClient(client);

        await Assert.ThrowsAsync<RequestUnderstandingInvalidResponseException>(() =>
            gateway.UnderstandAsync(
                new RequestUnderstandingRequest("Repair a tap"),
                ValidOptions(),
                CancellationToken.None));
    }

    [Fact]
    public async Task UnderstandAsync_RejectsMalformedJson()
    {
        using var client = CreateClient("{not-json", HttpStatusCode.OK);
        var gateway = new RequestUnderstandingClient(client);

        await Assert.ThrowsAsync<RequestUnderstandingInvalidResponseException>(() =>
            gateway.UnderstandAsync(
                new RequestUnderstandingRequest("Repair a tap"),
                ValidOptions(),
                CancellationToken.None));
    }

    [Fact]
    public async Task UnderstandAsync_ReportsUpstreamFailureAsUnavailable()
    {
        using var client = CreateClient("unavailable", HttpStatusCode.ServiceUnavailable);
        var gateway = new RequestUnderstandingClient(client);

        await Assert.ThrowsAsync<RequestUnderstandingUnavailableException>(() =>
            gateway.UnderstandAsync(
                new RequestUnderstandingRequest("Repair a tap"),
                ValidOptions(),
                CancellationToken.None));
    }

    [Fact]
    public async Task UnderstandAsync_ReportsTimeoutAsUnavailable()
    {
        using var client = CreateClient(
            new StubHttpMessageHandler(
                string.Empty,
                HttpStatusCode.OK,
                new TaskCanceledException("Timed out")));
        var gateway = new RequestUnderstandingClient(client);

        await Assert.ThrowsAsync<RequestUnderstandingUnavailableException>(() =>
            gateway.UnderstandAsync(
                new RequestUnderstandingRequest("Repair a tap"),
                ValidOptions(),
                CancellationToken.None));
    }

    [Fact]
    public async Task Endpoint_RejectsWhitespaceWithoutCallingPython()
    {
        await using var dbContext = CreateDbContext();
        var client = new StubRequestUnderstandingClient();

        var result = await RequestUnderstandingEndpoints.UnderstandAsync(
            new RequestUnderstandingRequest("   "),
            client,
            dbContext,
            CancellationToken.None);

        var badRequest = Assert.IsType<
            BadRequest<IReadOnlyDictionary<string, string[]>>>(result.Result);
        Assert.Equal(
            "Request is required.",
            badRequest.Value!["Request"].Single());
        Assert.Equal(0, client.CallCount);
    }

    [Fact]
    public async Task Endpoint_BuildsOptionsFromActiveCatalogueOnly()
    {
        await using var dbContext = CreateDbContext();
        dbContext.Add(new ServiceCategory
        {
            Id = CategoryId,
            Name = "Home Maintenance",
            Services =
            {
                new Service
                {
                    Id = ServiceId,
                    Name = "Kitchen Faucet Repair",
                    CategoryId = CategoryId,
                },
                new Service
                {
                    Id = Guid.NewGuid(),
                    Name = "Inactive service",
                    CategoryId = CategoryId,
                    IsActive = false,
                },
            },
        });
        await dbContext.SaveChangesAsync();
        var client = new StubRequestUnderstandingClient();

        var result = await RequestUnderstandingEndpoints.UnderstandAsync(
            new RequestUnderstandingRequest("Repair a tap"),
            client,
            dbContext,
            CancellationToken.None);

        var ok = Assert.IsType<Ok<RequestUnderstandingResponse>>(result.Result);
        Assert.True(ok.Value!.Matched);
        var option = Assert.Single(client.Options!);
        Assert.Equal("S001", option.OptionId);
        Assert.Equal(CategoryId, option.CategoryId);
        Assert.Equal(ServiceId, option.ServiceId);
        Assert.Equal("Kitchen Faucet Repair", option.ServiceName);
    }

    [Fact]
    public void Endpoint_PreservesCustomerAuthorization()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ContentRootPath = Path.GetTempPath(),
            EnvironmentName = "Testing",
        });
        builder.Services.AddAuthorization();
        builder.Services.AddDbContext<AppDbContext>(options =>
            options.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        builder.Services.AddSingleton<IRequestUnderstandingClient>(
            new StubRequestUnderstandingClient());
        var app = builder.Build();
        app.MapRequestUnderstanding();

        var endpoint = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(item =>
                item.RoutePattern.RawText == "/api/ai/request-understanding");
        var policy = endpoint.Metadata.GetMetadata<AuthorizationPolicy>();
        var roleRequirement = policy!.Requirements
            .OfType<RolesAuthorizationRequirement>()
            .Single();

        Assert.Contains("Customer", roleRequirement.AllowedRoles);
    }

    private static IReadOnlyList<RequestUnderstandingOption> ValidOptions() =>
    [
        new(
            "S001",
            CategoryId,
            "Home Maintenance",
            ServiceId,
            "Kitchen Faucet Repair"),
    ];

    private static HttpClient CreateClient(string content, HttpStatusCode statusCode) =>
        CreateClient(new StubHttpMessageHandler(content, statusCode));

    private static HttpClient CreateClient(StubHttpMessageHandler handler) =>
        new(handler)
        {
            BaseAddress = new Uri("http://127.0.0.1:8001/"),
        };

    private static AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private sealed class StubHttpMessageHandler(
        string content,
        HttpStatusCode statusCode,
        Exception? exception = null) : HttpMessageHandler
    {
        public string RequestBody { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (exception is not null)
            {
                throw exception;
            }

            Assert.Equal(
                "api/ai/request-understanding",
                request.RequestUri!.AbsolutePath.TrimStart('/'));
            RequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);

            return new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(
                    content,
                    Encoding.UTF8,
                    "application/json"),
            };
        }
    }

    private sealed class StubRequestUnderstandingClient : IRequestUnderstandingClient
    {
        public int CallCount { get; private set; }
        public IReadOnlyList<RequestUnderstandingOption>? Options { get; private set; }

        public Task<RequestUnderstandingResponse> UnderstandAsync(
            RequestUnderstandingRequest request,
            IReadOnlyList<RequestUnderstandingOption> options,
            CancellationToken cancellationToken)
        {
            CallCount++;
            Options = options;
            var option = options[0];
            return Task.FromResult(new RequestUnderstandingResponse(
                true,
                option.CategoryId,
                option.ServiceId,
                option.CategoryName,
                option.ServiceName,
                "Tap repair",
                "High"));
        }
    }
}
