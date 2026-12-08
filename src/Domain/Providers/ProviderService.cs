// <copyright file="ProviderService.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Domain.Services;

namespace LocalService.Domain.Providers;

public sealed class ProviderService
{
    public Guid ProviderId { get; set; }

    public Guid ServiceId { get; set; }

    public int ExperienceYears { get; set; }

    public decimal? StartingPrice { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ProviderProfile Provider { get; set; } = null!;

    public Service Service { get; set; } = null!;
}
