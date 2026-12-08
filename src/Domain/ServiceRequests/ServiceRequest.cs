// <copyright file="ServiceRequest.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Domain.Bookings;
using LocalService.Domain.Identity;
using LocalService.Domain.Services;

namespace LocalService.Domain.ServiceRequests;

public enum ServiceRequestUrgency
{
    Low,
    Medium,
    High,
    Emergency,
}

public enum ServiceRequestStatus
{
    Open,
    Completed,
    Cancelled,
}

public sealed class ServiceRequest
{
    public Guid Id { get; set; }

    public Guid CustomerId { get; set; }

    public required string OriginalDescription { get; set; }

    public Guid? CategoryId { get; set; }

    public Guid? ServiceId { get; set; }

    public string? ProblemDescription { get; set; }

    public ServiceRequestUrgency? Urgency { get; set; }

    public DateOnly PreferredDate { get; set; }

    public TimeOnly PreferredStartTime { get; set; }

    public TimeOnly PreferredEndTime { get; set; }

    public required string TimeZoneId { get; set; }

    public string? Locality { get; set; }

    public required string City { get; set; }

    public required string State { get; set; }

    public required string Country { get; set; }

    public string? PostalCode { get; set; }

    public double? Latitude { get; set; }

    public double? Longitude { get; set; }

    public ServiceRequestStatus Status { get; set; } = ServiceRequestStatus.Open;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ApplicationUser Customer { get; set; } = null!;

    public ServiceCategory? Category { get; set; }

    public Service? Service { get; set; }

    public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
}
