// <copyright file="Review.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Domain.Bookings;

namespace LocalService.Domain.Reviews;

public sealed class Review
{
    public Guid Id { get; set; }

    public Guid BookingId { get; set; }

    public int? Rating { get; set; }

    public string? Comment { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Booking Booking { get; set; } = null!;

    public ICollection<ReviewAnalysisRun> AnalysisRuns { get; set; } = new List<ReviewAnalysisRun>();
}
