// <copyright file="ProviderServiceConfiguration.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Domain.Providers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LocalService.Infrastructure.Persistence;

internal sealed class ProviderServiceConfiguration : IEntityTypeConfiguration<ProviderService>
{
    public void Configure(EntityTypeBuilder<ProviderService> builder)
    {
        builder.ToTable("ProviderServices", table =>
        {
            table.HasCheckConstraint(
                "CK_ProviderServices_ExperienceYears_NonNegative",
                "\"ExperienceYears\" >= 0");
            table.HasCheckConstraint(
                "CK_ProviderServices_StartingPrice_NonNegative",
                "\"StartingPrice\" IS NULL OR \"StartingPrice\" >= 0");
        });

        builder.HasKey(providerService => new
        {
            providerService.ProviderId,
            providerService.ServiceId,
        });

        builder.HasIndex(providerService => providerService.ServiceId);

        builder.Property(providerService => providerService.ExperienceYears)
            .IsRequired();

        builder.Property(providerService => providerService.StartingPrice)
            .HasPrecision(10, 2);

        builder.Property(providerService => providerService.IsActive)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(providerService => providerService.CreatedAt)
            .IsRequired();

        builder.Property(providerService => providerService.UpdatedAt)
            .IsRequired();

        builder.HasOne(providerService => providerService.Provider)
            .WithMany(provider => provider.ProviderServices)
            .HasForeignKey(providerService => providerService.ProviderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(providerService => providerService.Service)
            .WithMany(service => service.ProviderServices)
            .HasForeignKey(providerService => providerService.ServiceId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
