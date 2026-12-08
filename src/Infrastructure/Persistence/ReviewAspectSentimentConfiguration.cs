// <copyright file="ReviewAspectSentimentConfiguration.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using LocalService.Domain.Reviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LocalService.Infrastructure.Persistence;

internal sealed class ReviewAspectSentimentConfiguration : IEntityTypeConfiguration<ReviewAspectSentiment>
{
    public void Configure(EntityTypeBuilder<ReviewAspectSentiment> builder)
    {
        builder.ToTable("ReviewAspectSentiments", table =>
        {
            table.HasCheckConstraint(
                "CK_ReviewAspectSentiments_Aspect_Valid",
                "\"Aspect\" IN ('Workmanship', 'Punctuality', 'Communication', 'PriceTransparency')");

            table.HasCheckConstraint(
                "CK_ReviewAspectSentiments_Sentiment_Valid",
                "\"Sentiment\" IN ('Positive', 'Negative', 'Neutral')");

            table.HasCheckConstraint(
                "CK_ReviewAspectSentiments_Confidence_Range",
                "\"Confidence\" IS NULL OR \"Confidence\" BETWEEN 0 AND 1");
        });

        builder.HasKey(sentiment => sentiment.Id);

        builder.Property(sentiment => sentiment.Aspect)
            .HasConversion<string>()
            .IsRequired();

        builder.Property(sentiment => sentiment.Sentiment)
            .HasConversion<string>()
            .IsRequired();

        builder.Property(sentiment => sentiment.Confidence)
            .HasPrecision(5, 4);

        builder.Property(sentiment => sentiment.EvidenceText)
            .HasMaxLength(1000);

        builder.HasIndex(sentiment => new { sentiment.AnalysisRunId, sentiment.Aspect })
            .IsUnique();

        builder.HasOne(sentiment => sentiment.AnalysisRun)
            .WithMany(run => run.AspectSentiments)
            .HasForeignKey(sentiment => sentiment.AnalysisRunId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
