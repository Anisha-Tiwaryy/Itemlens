namespace ItemLens.Application.Contracts;

public sealed record AssessmentSummaryDto(Guid Id, string Code, string Title, int TimeLimitMinutes, int ScoredItemCount);

/// <summary>An item as a candidate sees it: no key, no statistics.</summary>
public sealed record CandidateItemDto(int Id, int Position, string Stem, IReadOnlyDictionary<char, string> Options);

public sealed record CandidateAssessmentDto(Guid Id, string Title, int TimeLimitMinutes, IReadOnlyList<CandidateItemDto> Items);

public sealed record StartAttemptRequest(Guid AssessmentId, string CandidateRef);

public sealed record AttemptStartedDto(Guid AttemptId, DateTimeOffset StartedAt, DateTimeOffset Deadline);

public sealed record RecordResponseRequest(char Option, int ElapsedMs);

public sealed record ScoreResultDto(
    Guid AttemptId, int RawScore, int ScoredItems, double PercentCorrect, double Percentile,
    double ResponseTimeEffort, int FastCorrectResponses, IReadOnlyList<string> IntegrityFlags);

public sealed record ItemHealthDto(
    int Position, string Stem, string Status, char StoredKey, double PValue, double PointBiserial,
    double DeltaMH, string DifCategory, string DifFavours, bool MiskeySuspected, char? SuggestedKey,
    bool PossiblyLeaked, string? Priority, IReadOnlyList<string> Reasons);

public sealed record CompromisedItemDto(int Position, double FlaggedFastCorrectRate, double PopulationFastCorrectRate);

public sealed record IntegritySummaryDto(
    int Candidates, int LowEffort, int PreknowledgeSuspected, double FastCorrectBaseline,
    IReadOnlyList<CompromisedItemDto> CompromisedItems);

public sealed record ReliabilityDto(double Kr20AsPiloted, double Kr20Cleaned, double Kr20Operational, double SemOperational, int OperationalItems, int IncludedCandidates);

public sealed record DetectionScoreDto(string Check, int Planted, int Flagged, int TruePositives, double Recall, double Precision);

public sealed record PilotOverviewDto(string Assessment, int Candidates, int Items, ReliabilityDto Reliability, IReadOnlyList<DetectionScoreDto> Evaluation);
