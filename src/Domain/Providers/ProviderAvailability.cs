// <copyright file="ProviderAvailability.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

namespace LocalService.Domain.Providers;

public sealed class ProviderAvailability
{
    public Guid Id { get; set; }

    public Guid ProviderId { get; set; }

    public DayOfWeek DayOfWeek { get; set; }

    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ProviderProfile Provider { get; set; } = null!;
}
