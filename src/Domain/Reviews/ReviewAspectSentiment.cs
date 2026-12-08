// <copyright file="ReviewAspectSentiment.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

namespace LocalService.Domain.Reviews;

public enum ReviewAspect
{
    Workmanship,
    Punctuality,
    Communication,
    PriceTransparency,
}

public enum ReviewSentiment
{
    Positive,
    Negative,
    Neutral,
}

public sealed class ReviewAspectSentiment
{
    public Guid Id { get; set; }

    public Guid AnalysisRunId { get; set; }

    public ReviewAspect Aspect { get; set; }

    public ReviewSentiment Sentiment { get; set; }

    public decimal? Confidence { get; set; }

    public string? EvidenceText { get; set; }

    public ReviewAnalysisRun AnalysisRun { get; set; } = null!;
}
