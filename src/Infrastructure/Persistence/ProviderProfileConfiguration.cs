// <copyright file="ProviderProfileConfiguration.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Domain.Providers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LocalService.Infrastructure.Persistence;

internal sealed class ProviderProfileConfiguration : IEntityTypeConfiguration<ProviderProfile>
{
    public void Configure(EntityTypeBuilder<ProviderProfile> builder)
    {
        builder.ToTable("ProviderProfiles");
        builder.HasKey(profile => profile.UserId);

        builder.Property(profile => profile.Bio)
            .HasMaxLength(2000);

        builder.Property(profile => profile.VerificationStatus)
            .HasConversion<string>()
            .IsRequired()
            .HasDefaultValue(ProviderVerificationStatus.Pending);

        builder.Property(profile => profile.VerificationRemarks)
            .HasMaxLength(2000);

        builder.Property(profile => profile.Locality)
            .HasMaxLength(200);

        builder.Property(profile => profile.City)
            .HasMaxLength(200);

        builder.Property(profile => profile.State)
            .HasMaxLength(200);

        builder.Property(profile => profile.Country)
            .HasMaxLength(200);

        builder.Property(profile => profile.PostalCode)
            .HasMaxLength(32);

        builder.Property(profile => profile.CreatedAt)
            .IsRequired();

        builder.Property(profile => profile.UpdatedAt)
            .IsRequired();

        builder.HasOne(profile => profile.User)
            .WithOne(user => user.ProviderProfile)
            .HasForeignKey<ProviderProfile>(profile => profile.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(profile => profile.Reviewer)
            .WithMany()
            .HasForeignKey(profile => profile.ReviewedBy)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
