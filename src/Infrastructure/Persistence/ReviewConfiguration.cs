// <copyright file="ReviewConfiguration.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Domain.Reviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LocalService.Infrastructure.Persistence;

internal sealed class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> builder)
    {
        builder.ToTable("Reviews", table =>
        {
            table.HasCheckConstraint(
                "CK_Reviews_Rating_Range",
                "\"Rating\" IS NULL OR \"Rating\" BETWEEN 1 AND 5");

            table.HasCheckConstraint(
                "CK_Reviews_Rating_Or_Comment_Required",
                "\"Rating\" IS NOT NULL OR (\"Comment\" IS NOT NULL AND \"Comment\" ~ '[^[:space:]]')");
        });

        builder.HasKey(review => review.Id);

        builder.Property(review => review.Comment)
            .HasMaxLength(2000);

        builder.Property(review => review.CreatedAt)
            .IsRequired();

        builder.Property(review => review.UpdatedAt)
            .IsRequired();

        builder.HasIndex(review => review.BookingId)
            .IsUnique();

        builder.HasOne(review => review.Booking)
            .WithOne(booking => booking.Review)
            .HasForeignKey<Review>(review => review.BookingId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
