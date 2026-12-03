using ItemLens.Application.Abstractions;
using ItemLens.Application.Analysis;
using ItemLens.Application.Contracts;
using ItemLens.Application.Integrity;
using ItemLens.Application.Simulation;
using ItemLens.Domain;

namespace ItemLens.Application.Services;

/// <summary>Norms learned from the pilot that live scoring needs.</summary>
public interface IPilotNorms
{
    IReadOnlyList<ItemTimingNorm> TimingNorms { get; }
    double FastCorrectBaseline { get; }

    /// <summary>Sorted percent-correct scores of the cleaned pilot sample on the operational form.</summary>
    IReadOnlyList<double> NormPercentScores { get; }
}

/// <summary>
/// Owns the pilot: runs the simulation and review pipeline once, seeds the assessment into storage and
/// moves every P1 item to UnderReview so it is not scored until a reviewer clears it.
/// </summary>
public sealed class PilotReviewService : IPilotNorms
{
    private readonly PilotDataset _data;
    private readonly PilotAnalysisResult _result;

    public PilotReviewService(SimulationOptions? options = null)
    {
        _data = PilotSimulator.Run(options);
        _result = PilotAnalysis.Run(_data);
    }

    public Guid AssessmentId => _data.Assessment.Id;
    public PilotAnalysisResult Result => _result;
    public IReadOnlyList<ItemTimingNorm> TimingNorms => _result.Integrity.Norms;
    public double FastCorrectBaseline => _result.Integrity.FastCorrectBaselineRate;
    public IReadOnlyList<double> NormPercentScores => _result.NormPercentScores;

    /// <summary>Stores the piloted assessment (once) with P1 items held for review.</summary>
    public async Task SeedAsync(IAssessmentRepository repository, CancellationToken ct = default)
    {
        if (await repository.AnyAsync(ct)) return;
        var assessment = _data.Assessment;
        foreach (var health in _result.Items.Where(h => h.Priority == ReviewPriority.P1))
        {
            var item = assessment.Items.Single(i => i.Position == health.Position);
            item.Status = ItemStatus.UnderReview;
            item.ReviewNote = string.Join("; ", health.Reasons);
        }
        await repository.AddAsync(assessment, ct);
    }

    public IReadOnlyList<ItemHealthDto> GetItemHealth(Assessment stored) =>
        _result.Items.Select(h =>
        {
            var item = stored.Items.Single(i => i.Position == h.Position);
            return new ItemHealthDto(h.Position, h.Stem, item.Status.ToString(), h.StoredKey, Math.Round(h.PValue, 3),
                Math.Round(h.PointBiserial, 3), Math.Round(h.Dif.DeltaMH, 2), h.Dif.Category.ToString(), h.Dif.Favours,
                h.MiskeySuspected, h.SuggestedKey, h.PossiblyLeaked, h.Priority?.ToString(), h.Reasons);
        }).ToList();

    public IntegritySummaryDto GetIntegritySummary()
    {
        var i = _result.Integrity;
        return new IntegritySummaryDto(i.Candidates.Count, i.Candidates.Count(c => c.LowEffort), i.Candidates.Count(c => c.PreknowledgeSuspected),
            Math.Round(i.FastCorrectBaselineRate, 3),
            i.CompromisedItems.Select(c => new CompromisedItemDto(c.Position, Math.Round(c.FlaggedFastCorrectRate, 3), Math.Round(c.PopulationFastCorrectRate, 4))).ToList());
    }

    public PilotOverviewDto GetOverview()
    {
        var r = _result.Reliability;
        var evaluation = GroundTruthEvaluation.Evaluate(_data, _result)
            .Select(s => new DetectionScoreDto(s.Check, s.Planted, s.Flagged, s.TruePositives, Math.Round(s.Recall, 3), Math.Round(s.Precision, 3)))
            .ToList();
        return new PilotOverviewDto(_data.Assessment.Title, _data.CandidateCount, _data.ItemCount,
            new ReliabilityDto(Math.Round(r.Kr20AsPiloted, 3), Math.Round(r.Kr20Cleaned, 3), Math.Round(r.Kr20Operational, 3),
                Math.Round(r.SemOperational, 2), r.OperationalItems, r.IncludedCandidates),
            evaluation);
    }
}
