using ItemLens.Application.Integrity;
using ItemLens.Application.Psychometrics;
using ItemLens.Application.Simulation;
using ItemLens.Application.Statistics;

namespace ItemLens.Application.Analysis;

public enum ReviewPriority { P1 = 1, P2 = 2, P3 = 3 }

public sealed record ItemHealth(
    int Position, string Stem, char StoredKey, double PValue, double PointBiserial,
    bool MiskeySuspected, char? SuggestedKey, DifResult Dif, bool PossiblyLeaked,
    ReviewPriority? Priority, IReadOnlyList<string> Reasons);

public sealed record ReliabilitySummary(double Kr20AsPiloted, double Kr20Cleaned, double Kr20Operational, double SemOperational, int OperationalItems, int IncludedCandidates);

public sealed class PilotAnalysisResult
{
    public required IReadOnlyList<ItemHealth> Items { get; init; }
    public required IntegrityReport Integrity { get; init; }
    public required ReliabilitySummary Reliability { get; init; }
    public required IReadOnlyList<int> IncludedCandidates { get; init; }
    public required char[] CorrectedKeys { get; init; }

    /// <summary>Percent-correct scores of the cleaned pilot sample, used as the norm group for percentiles.</summary>
    public required double[] NormPercentScores { get; init; }
}

/// <summary>
/// Runs the full review pipeline on a pilot: effort filtering, item analysis, miskey detection,
/// Mantel-Haenszel DIF, leak detection and reliability, then builds a prioritised item review queue.
/// </summary>
public static class PilotAnalysis
{
    public const double LowDiscrimination = 0.15;
    public const double TooEasy = 0.95;
    public const double TooHard = 0.20;

    public static PilotAnalysisResult Run(PilotDataset data)
    {
        char[] storedKeys = data.StoredKeys;
        int n = data.CandidateCount, k = data.ItemCount;

        // 1. Integrity first, so low-effort and pre-knowledge candidates do not distort item statistics.
        var integrity = IntegrityAnalyzer.Analyze(data.Responses, data.Seconds, storedKeys);
        var included = integrity.Candidates.Where(c => !c.LowEffort && !c.PreknowledgeSuspected).Select(c => c.Candidate).ToList();

        // 2. Item analysis and miskey detection.
        var itemStats = ItemAnalyzer.Analyze(data.Responses, storedKeys, included);
        var corrected = (char[])storedKeys.Clone();
        foreach (var s in itemStats.Where(s => s.MiskeySuspected && s.SuggestedKey.HasValue))
            corrected[s.Position - 1] = s.SuggestedKey!.Value;

        // 3. DIF on corrected keys; suspected miskeys and leaked items stay out of the matching score.
        var scoredCorrected = ItemAnalyzer.Score(data.Responses, corrected);
        var leaked = integrity.CompromisedItems.Select(c => c.Position).ToHashSet();
        var anchorExclusions = itemStats.Where(s => s.MiskeySuspected).Select(s => s.Position - 1)
            .Concat(leaked.Select(p => p - 1)).ToList();
        var dif = MantelHaenszelDif.Analyze(scoredCorrected, data.Groups, included, anchorExclusions);

        // 4. Review queue.
        var health = new List<ItemHealth>(k);
        var items = data.Assessment.Items.OrderBy(i => i.Position).ToList();
        for (int j = 0; j < k; j++)
        {
            var s = itemStats[j];
            var reasons = new List<string>();
            ReviewPriority? priority = null;
            void Raise(ReviewPriority p, string reason)
            {
                reasons.Add(reason);
                if (priority is null || p < priority) priority = p;
            }

            if (s.MiskeySuspected) Raise(ReviewPriority.P1, $"Possible miskey: strong candidates prefer option {s.SuggestedKey}");
            if (dif[j].Category == DifCategory.C) Raise(ReviewPriority.P1, $"Large DIF (ETS C), favours {dif[j].Favours.ToLowerInvariant()} group");
            if (leaked.Contains(j + 1)) Raise(ReviewPriority.P1, "Possibly leaked: answered fast and correctly by flagged candidates");
            if (dif[j].Category == DifCategory.B) Raise(ReviewPriority.P2, $"Moderate DIF (ETS B), favours {dif[j].Favours.ToLowerInvariant()} group");
            if (!s.MiskeySuspected && s.PointBiserial < LowDiscrimination) Raise(ReviewPriority.P2, $"Low discrimination (r = {s.PointBiserial:F2})");
            if (s.PValue > TooEasy) Raise(ReviewPriority.P3, $"Too easy (p = {s.PValue:F2})");
            if (!s.MiskeySuspected && s.PValue < TooHard) Raise(ReviewPriority.P3, $"Very hard (p = {s.PValue:F2})");

            health.Add(new ItemHealth(j + 1, items[j].Stem, storedKeys[j], s.PValue, s.PointBiserial, s.MiskeySuspected,
                s.SuggestedKey, dif[j], leaked.Contains(j + 1), priority, reasons));
        }

        // 5. Reliability: as piloted (stored keys, everyone), after cleaning (corrected keys, effort-filtered
        //    candidates, same 40 items), and for the operational form (items with no P1 issue).
        var all = Enumerable.Range(0, n).ToList();
        var allItems = Enumerable.Range(0, k).ToList();
        var scoredStored = ItemAnalyzer.Score(data.Responses, storedKeys);
        double asPiloted = Psychometrics.Reliability.Kr20(scoredStored, all, allItems);
        double cleaned = Psychometrics.Reliability.Kr20(scoredCorrected, included, allItems);
        var operationalItems = allItems.Where(j => health[j].Priority != ReviewPriority.P1).ToList();
        double operational = Psychometrics.Reliability.Kr20(scoredCorrected, included, operationalItems);
        var operationalTotals = included.Select(c => operationalItems.Sum(j => (double)scoredCorrected[c, j])).ToArray();
        double sdOperational = Stats.StdDev(operationalTotals);

        var reliability = new ReliabilitySummary(asPiloted, cleaned, operational,
            Psychometrics.Reliability.Sem(operational, sdOperational), operationalItems.Count, included.Count);

        return new PilotAnalysisResult
        {
            Items = health,
            Integrity = integrity,
            Reliability = reliability,
            IncludedCandidates = included,
            CorrectedKeys = corrected,
            NormPercentScores = operationalTotals.Select(t => 100.0 * t / operationalItems.Count).OrderBy(v => v).ToArray(),
        };
    }
}
