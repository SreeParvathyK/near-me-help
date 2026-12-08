// <copyright file="ReviewAnalysisRunConfiguration.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Domain.Reviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LocalService.Infrastructure.Persistence;

internal sealed class ReviewAnalysisRunConfiguration : IEntityTypeConfiguration<ReviewAnalysisRun>
{
    public void Configure(EntityTypeBuilder<ReviewAnalysisRun> builder)
    {
        builder.ToTable("ReviewAnalysisRuns", table =>
            table.HasCheckConstraint(
                "CK_ReviewAnalysisRuns_ProcessedAt_Matches_Status",
                "(\"Status\" IN ('Pending', 'Processing') AND \"ProcessedAt\" IS NULL) OR " +
                "(\"Status\" IN ('Completed', 'Failed') AND \"ProcessedAt\" IS NOT NULL)"));

        builder.HasKey(run => run.Id);

        builder.Property(run => run.ModelName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(run => run.ModelVersion)
            .HasMaxLength(100);

        builder.Property(run => run.InputText)
            .HasMaxLength(2000)
            .IsRequired();

        builder.Property(run => run.Status)
            .HasConversion<string>()
            .IsRequired();

        builder.Property(run => run.CreatedAt)
            .IsRequired();

        builder.HasIndex(run => new { run.ReviewId, run.CreatedAt });

        builder.HasOne(run => run.Review)
            .WithMany(review => review.AnalysisRuns)
            .HasForeignKey(run => run.ReviewId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
