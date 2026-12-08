// <copyright file="ProviderAvailabilityConfiguration.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Domain.Providers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LocalService.Infrastructure.Persistence;

internal sealed class ProviderAvailabilityConfiguration : IEntityTypeConfiguration<ProviderAvailability>
{
    public void Configure(EntityTypeBuilder<ProviderAvailability> builder)
    {
        builder.ToTable("ProviderAvailabilities", table =>
            table.HasCheckConstraint(
                "CK_ProviderAvailabilities_StartTime_Before_EndTime",
                "\"StartTime\" < \"EndTime\""));

        builder.HasKey(availability => availability.Id);

        builder.Property(availability => availability.DayOfWeek)
            .HasConversion<string>()
            .IsRequired();

        builder.Property(availability => availability.StartTime)
            .HasColumnType("time without time zone")
            .IsRequired();

        builder.Property(availability => availability.EndTime)
            .HasColumnType("time without time zone")
            .IsRequired();

        builder.Property(availability => availability.CreatedAt)
            .IsRequired();

        builder.Property(availability => availability.UpdatedAt)
            .IsRequired();

        builder.HasIndex(availability => new { availability.ProviderId, availability.DayOfWeek });

        builder.HasOne(availability => availability.Provider)
            .WithMany(provider => provider.ProviderAvailabilities)
            .HasForeignKey(availability => availability.ProviderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
