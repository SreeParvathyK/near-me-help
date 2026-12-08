// <copyright file="NotificationConfiguration.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Domain.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LocalService.Infrastructure.Persistence.Configurations;

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications", table =>
        {
            table.HasCheckConstraint(
                "CK_Notifications_RelatedEntity_Paired",
                "(\"RelatedEntityType\" IS NULL AND \"RelatedEntityId\" IS NULL) OR " +
                "(\"RelatedEntityType\" IS NOT NULL AND \"RelatedEntityId\" IS NOT NULL)");

            table.HasCheckConstraint(
                "CK_Notifications_ReadAt_Matches_IsRead",
                "(\"IsRead\" = FALSE AND \"ReadAt\" IS NULL) OR (\"IsRead\" = TRUE AND \"ReadAt\" IS NOT NULL)");

            table.HasCheckConstraint(
                "CK_Notifications_Type_Valid",
                "\"Type\" IN ('NewBookingRequest', 'BookingAccepted', 'BookingRejected', " +
                "'BookingCancelledByCustomer', 'BookingCancelledByProvider', 'BookingCompleted', " +
                "'ReviewSubmitted', 'ReviewUpdated', 'ProviderVerificationApproved', " +
                "'ProviderVerificationRejected', 'ProviderVerificationRequested', 'ProviderVerificationResubmitted')");
        });

        builder.HasKey(notification => notification.Id);

        builder.Property(notification => notification.RecipientUserId)
            .IsRequired();

        builder.Property(notification => notification.Type)
            .HasConversion<string>()
            .IsRequired();

        builder.Property(notification => notification.Title)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(notification => notification.Message)
            .HasMaxLength(1000)
            .IsRequired();

        builder.Property(notification => notification.RelatedEntityType)
            .HasMaxLength(100);

        builder.Property(notification => notification.DeduplicationKey)
            .HasMaxLength(200);

        builder.Property(notification => notification.IsRead)
            .IsRequired();

        builder.Property(notification => notification.CreatedAt)
            .IsRequired();

        builder.HasIndex(notification => new { notification.RecipientUserId, notification.CreatedAt });

        builder.HasIndex(notification => new { notification.RecipientUserId, notification.IsRead, notification.CreatedAt });

        builder.HasIndex(notification => new { notification.RecipientUserId, notification.DeduplicationKey })
            .IsUnique();

        builder.HasOne(notification => notification.RecipientUser)
            .WithMany()
            .HasForeignKey(notification => notification.RecipientUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
