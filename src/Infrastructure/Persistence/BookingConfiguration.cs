// <copyright file="BookingConfiguration.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Domain.Bookings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LocalService.Infrastructure.Persistence;

internal sealed class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.ToTable("Bookings", table =>
        {
            table.HasCheckConstraint(
                "CK_Bookings_Cancelled_Requires_Actor_And_CancelledAt",
                "\"Status\" <> 'Cancelled' OR (\"CancellationActor\" IS NOT NULL AND \"CancelledAt\" IS NOT NULL)");

            table.HasCheckConstraint(
                "CK_Bookings_NotCancelled_Has_No_Cancellation_Details",
                "\"Status\" = 'Cancelled' OR (\"CancellationActor\" IS NULL AND \"CancelledAt\" IS NULL AND \"CancellationReason\" IS NULL)");

            table.HasCheckConstraint(
                "CK_Bookings_ProviderResponseAt_Matches_Status",
                "(\"Status\" = 'Pending' AND \"ProviderResponseAt\" IS NULL) OR (\"Status\" IN ('Accepted', 'Rejected', 'Completed') AND \"ProviderResponseAt\" IS NOT NULL) OR \"Status\" = 'Cancelled'");

            table.HasCheckConstraint(
                "CK_Bookings_CompletedAt_Matches_Completed_Status",
                "(\"Status\" = 'Completed' AND \"CompletedAt\" IS NOT NULL) OR (\"Status\" <> 'Completed' AND \"CompletedAt\" IS NULL)");
        });

        builder.HasKey(booking => booking.Id);

        builder.Property(booking => booking.Status)
            .HasConversion<string>()
            .IsRequired()
            .HasDefaultValue(BookingStatus.Pending);

        builder.Property(booking => booking.CancellationActor)
            .HasConversion<string>();

        builder.Property(booking => booking.CancellationReason)
            .HasMaxLength(1000);

        builder.Property(booking => booking.CreatedAt)
            .IsRequired();

        builder.Property(booking => booking.UpdatedAt)
            .IsRequired();

        builder.HasIndex(booking => booking.ServiceRequestId);

        builder.HasIndex(booking => new { booking.ProviderId, booking.Status });

        builder.HasIndex(booking => booking.ServiceRequestId, "UX_Bookings_ServiceRequestId_Active")
            .IsUnique()
            .HasFilter("\"Status\" IN ('Pending', 'Accepted')");

        builder.HasOne(booking => booking.ServiceRequest)
            .WithMany(request => request.Bookings)
            .HasForeignKey(booking => booking.ServiceRequestId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(booking => booking.Provider)
            .WithMany(provider => provider.Bookings)
            .HasForeignKey(booking => booking.ProviderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
