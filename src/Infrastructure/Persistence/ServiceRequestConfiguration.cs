// <copyright file="ServiceRequestConfiguration.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Domain.ServiceRequests;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LocalService.Infrastructure.Persistence;

internal sealed class ServiceRequestConfiguration : IEntityTypeConfiguration<ServiceRequest>
{
    public void Configure(EntityTypeBuilder<ServiceRequest> builder)
    {
        builder.ToTable("ServiceRequests", table =>
        {
            table.HasCheckConstraint(
                "CK_ServiceRequests_PreferredStartTime_Before_PreferredEndTime",
                "\"PreferredEndTime\" > \"PreferredStartTime\"");

            table.HasCheckConstraint(
                "CK_ServiceRequests_Latitude_Range",
                "\"Latitude\" IS NULL OR (\"Latitude\" >= -90 AND \"Latitude\" <= 90)");

            table.HasCheckConstraint(
                "CK_ServiceRequests_Longitude_Range",
                "\"Longitude\" IS NULL OR (\"Longitude\" >= -180 AND \"Longitude\" <= 180)");
        });

        builder.HasKey(request => request.Id);

        builder.Property(request => request.OriginalDescription)
            .HasMaxLength(2000)
            .IsRequired();

        builder.Property(request => request.ProblemDescription)
            .HasMaxLength(2000);

        builder.Property(request => request.Urgency)
            .HasConversion<string>();

        builder.Property(request => request.PreferredDate)
            .HasColumnType("date")
            .IsRequired();

        builder.Property(request => request.PreferredStartTime)
            .HasColumnType("time without time zone")
            .IsRequired();

        builder.Property(request => request.PreferredEndTime)
            .HasColumnType("time without time zone")
            .IsRequired();

        builder.Property(request => request.TimeZoneId)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(request => request.Locality)
            .HasMaxLength(200);

        builder.Property(request => request.City)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(request => request.State)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(request => request.Country)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(request => request.PostalCode)
            .HasMaxLength(32);

        builder.Property(request => request.Status)
            .HasConversion<string>()
            .IsRequired()
            .HasDefaultValue(ServiceRequestStatus.Open);

        builder.Property(request => request.CreatedAt)
            .IsRequired();

        builder.Property(request => request.UpdatedAt)
            .IsRequired();

        builder.HasIndex(request => new { request.CustomerId, request.Status });

        builder.HasIndex(request => request.Status);

        builder.HasIndex(request => request.CategoryId);

        builder.HasIndex(request => request.ServiceId);

        builder.HasOne(request => request.Customer)
            .WithMany()
            .HasForeignKey(request => request.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(request => request.Category)
            .WithMany()
            .HasForeignKey(request => request.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(request => request.Service)
            .WithMany()
            .HasForeignKey(request => request.ServiceId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
