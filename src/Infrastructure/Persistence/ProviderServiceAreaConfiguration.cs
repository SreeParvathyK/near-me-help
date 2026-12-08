// <copyright file="ProviderServiceAreaConfiguration.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Domain.Providers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LocalService.Infrastructure.Persistence;

internal sealed class ProviderServiceAreaConfiguration : IEntityTypeConfiguration<ProviderServiceArea>
{
    public void Configure(EntityTypeBuilder<ProviderServiceArea> builder)
    {
        builder.ToTable("ProviderServiceAreas");
        builder.HasKey(area => area.Id);

        builder.Property(area => area.Locality)
            .HasMaxLength(200);

        builder.Property(area => area.City)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(area => area.State)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(area => area.Country)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(area => area.PostalCode)
            .HasMaxLength(32);

        builder.Property(area => area.CreatedAt)
            .IsRequired();

        builder.Property(area => area.UpdatedAt)
            .IsRequired();

        builder.HasIndex(area => new
        {
            area.ProviderId,
            area.Locality,
            area.City,
            area.State,
            area.Country,
            area.PostalCode,
        })
            .IsUnique()
            .AreNullsDistinct(false);

        builder.HasOne(area => area.Provider)
            .WithMany(provider => provider.ProviderServiceAreas)
            .HasForeignKey(area => area.ProviderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
