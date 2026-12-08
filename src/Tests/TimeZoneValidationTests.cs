// <copyright file="TimeZoneValidationTests.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Api.Bookings;
using LocalService.Api.ServiceRequests;
using Xunit;

namespace LocalService.Tests;

public sealed class TimeZoneValidationTests
{
    [Theory]
    [InlineData("Asia/Kolkata")]
    [InlineData("Asia/Calcutta")]
    [InlineData("UTC")]
    public void ServiceRequests_AcceptSupportedTimeZoneIds(string timeZoneId)
    {
        var accepted = ServiceRequestEndpoints.TryGetTimeZone(
            timeZoneId,
            out var timeZone);

        Assert.True(accepted);
        Assert.NotNull(timeZone);
    }

    [Fact]
    public void ServiceRequests_AcceptAnInstalledSystemTimeZone()
    {
        var accepted = ServiceRequestEndpoints.TryGetTimeZone(
            TimeZoneInfo.Local.Id,
            out var timeZone);

        Assert.True(accepted);
        Assert.NotNull(timeZone);
    }

    [Fact]
    public void ServiceRequests_RejectInvalidTimeZoneId()
    {
        var accepted = ServiceRequestEndpoints.TryGetTimeZone(
            "Not/A-Time-Zone",
            out _);

        Assert.False(accepted);
    }

    [Fact]
    public void Bookings_AcceptIanaTimeZoneIds()
    {
        var accepted = BookingEndpoints.TryGetTimeZone(
            "Asia/Kolkata",
            out var timeZone);

        Assert.True(accepted);
        Assert.NotNull(timeZone);
    }
}
