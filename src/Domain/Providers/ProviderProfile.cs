// <copyright file="ProviderProfile.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Domain.Bookings;
using LocalService.Domain.Identity;

namespace LocalService.Domain.Providers;

public sealed class ProviderProfile
{
    public Guid UserId { get; set; }

    public string? Bio { get; set; }

    public ProviderVerificationStatus VerificationStatus { get; set; } =
        ProviderVerificationStatus.Pending;

    public string? VerificationRemarks { get; set; }

    public Guid? ReviewedBy { get; set; }

    public DateTimeOffset? ReviewedAt { get; set; }

    public string? Locality { get; set; }

    public string? City { get; set; }

    public string? State { get; set; }

    public string? Country { get; set; }

    public string? PostalCode { get; set; }

    public double? Latitude { get; set; }

    public double? Longitude { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ApplicationUser User { get; set; } = null!;

    public ApplicationUser? Reviewer { get; set; }

    public ICollection<ProviderService> ProviderServices { get; set; } = new List<ProviderService>();

    public ICollection<ProviderAvailability> ProviderAvailabilities { get; set; } = new List<ProviderAvailability>();

    public ICollection<ProviderServiceArea> ProviderServiceAreas { get; set; } = new List<ProviderServiceArea>();

    public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
}

public enum ProviderVerificationStatus
{
    Pending,
    Approved,
    Rejected,
    MoreInformationRequired,
}
