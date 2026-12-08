// <copyright file="ServiceConfiguration.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Domain.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LocalService.Infrastructure.Persistence;

internal sealed class ServiceConfiguration : IEntityTypeConfiguration<Service>
{
    public void Configure(EntityTypeBuilder<Service> builder)
    {
        builder.ToTable("Services");
        builder.HasKey(service => service.Id);

        builder.Property(service => service.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(service => service.Description)
            .HasMaxLength(2000);

        builder.Property(service => service.IsActive)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(service => service.CreatedAt)
            .IsRequired();

        builder.Property(service => service.UpdatedAt)
            .IsRequired();

        builder.Property(service => service.CategoryId)
            .IsRequired();

        builder.HasIndex(service => new { service.CategoryId, service.Name })
            .IsUnique();

        builder.HasOne(service => service.Category)
            .WithMany(category => category.Services)
            .HasForeignKey(service => service.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
