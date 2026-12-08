// <copyright file="ReviewAnalysisRun.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

namespace LocalService.Domain.Reviews;

public enum ReviewAnalysisStatus
{
    Pending,
    Processing,
    Completed,
    Failed,
}

public sealed class ReviewAnalysisRun
{
    public Guid Id { get; set; }

    public Guid ReviewId { get; set; }

    public required string ModelName { get; set; }

    public string? ModelVersion { get; set; }

    public required string InputText { get; set; }

    public ReviewAnalysisStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? ProcessedAt { get; set; }

    public Review Review { get; set; } = null!;

    public ICollection<ReviewAspectSentiment> AspectSentiments { get; set; } = new List<ReviewAspectSentiment>();
}
