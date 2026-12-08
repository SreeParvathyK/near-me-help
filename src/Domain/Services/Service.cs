// <copyright file="Service.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Domain.Providers;

namespace LocalService.Domain.Services;

public sealed class Service
{
    public Guid Id { get; set; }

    public required string Name { get; set; }

    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Guid CategoryId { get; set; }

    public ServiceCategory Category { get; set; } = null!;

    public ICollection<ProviderService> ProviderServices { get; set; } = new List<ProviderService>();
}
