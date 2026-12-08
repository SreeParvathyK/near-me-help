// <copyright file="Booking.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Domain.Providers;
using LocalService.Domain.Reviews;
using LocalService.Domain.ServiceRequests;

namespace LocalService.Domain.Bookings;

public enum BookingStatus
{
    Pending,
    Accepted,
    Rejected,
    Cancelled,
    Completed,
}

public enum BookingCancellationActor
{
    Customer,
    Provider,
    Admin,
}

public sealed class Booking
{
    public Guid Id { get; set; }

    public Guid ServiceRequestId { get; set; }

    public Guid ProviderId { get; set; }

    public BookingStatus Status { get; set; } = BookingStatus.Pending;

    public DateTimeOffset? ProviderResponseAt { get; set; }

    public BookingCancellationActor? CancellationActor { get; set; }

    public string? CancellationReason { get; set; }

    public DateTimeOffset? CancelledAt { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ServiceRequest ServiceRequest { get; set; } = null!;

    public ProviderProfile Provider { get; set; } = null!;

    public Review? Review { get; set; }
}
