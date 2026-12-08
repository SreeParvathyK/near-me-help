// <copyright file="ProviderServiceArea.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

namespace LocalService.Domain.Providers;

public sealed class ProviderServiceArea
{
    public Guid Id { get; set; }

    public Guid ProviderId { get; set; }

    public string? Locality { get; set; }

    public required string City { get; set; }

    public required string State { get; set; }

    public required string Country { get; set; }

    public string? PostalCode { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ProviderProfile Provider { get; set; } = null!;
}
