using ItemLens.Application.Contracts;
using ItemLens.Application.Integrity;
using ItemLens.Application.Statistics;
using ItemLens.Domain;

namespace ItemLens.Application.Services;

/// <summary>
/// Scores a submitted attempt on the operational (Active) items only and runs the same response-time
/// integrity checks the pilot used, with the pilot's timing norms.
/// </summary>
public static class LiveScoring
{
    public static ScoreResultDto Score(Assessment assessment, Attempt attempt, IPilotNorms norms)
    {
        var scored = assessment.Items.Where(i => i.Status == ItemStatus.Active).OrderBy(i => i.Position).ToList();
        if (scored.Count == 0) throw new InvalidOperationException("The assessment has no active items to score.");

        var byItem = attempt.Responses.ToDictionary(r => r.ItemId);
        var normByPosition = norms.TimingNorms.ToDictionary(n => n.Position);

        int raw = 0;
        foreach (var item in scored)
            if (byItem.TryGetValue(item.Id, out var r) && r.SelectedOption == item.Key) raw++;
        double percent = 100.0 * raw / scored.Count;

        // Integrity uses every answered item (scored or not), since timing evidence is valid on all of them.
        var answered = assessment.Items
            .Where(i => byItem.ContainsKey(i.Id) && normByPosition.ContainsKey(i.Position))
            .Select(i => (Item: i, Response: byItem[i.Id], Norm: normByPosition[i.Position]))
            .ToList();

        int rapid = answered.Count(a => a.Response.ElapsedMs / 1000.0 < a.Norm.RapidThresholdSeconds);
        double rte = answered.Count == 0 ? 0 : 1.0 - (double)rapid / answered.Count;

        var effortful = answered.Where(a => a.Response.ElapsedMs / 1000.0 >= a.Norm.RapidThresholdSeconds).ToList();
        double pace = effortful.Count == 0 ? 0
            : effortful.Average(a => Math.Log(a.Response.ElapsedMs / 1000.0) - a.Norm.MeanLogTime);
        int fastCorrect = effortful.Count(a => IntegrityAnalyzer.IsFastCorrect(
            a.Norm, a.Response.SelectedOption == a.Item.Key, a.Response.ElapsedMs / 1000.0, pace));

        // The pilot baseline is per full form; scale it to the number of items this candidate answered.
        double lambda = norms.FastCorrectBaseline * answered.Count / Math.Max(1, norms.TimingNorms.Count);
        double fastP = Stats.PoissonUpperTail(fastCorrect, lambda);

        var flags = new List<string>();
        if (answered.Count < assessment.Items.Count) flags.Add($"Incomplete: {assessment.Items.Count - answered.Count} items unanswered");
        if (answered.Count > 0 && rte < IntegrityAnalyzer.RteThreshold) flags.Add($"Low effort: {rapid} rapid guesses (RTE {rte:F2})");
        if (fastP < IntegrityAnalyzer.PreknowledgeAlpha) flags.Add($"Possible pre-knowledge: {fastCorrect} unusually fast correct answers");

        return new ScoreResultDto(attempt.Id, raw, scored.Count, Math.Round(percent, 1),
            Math.Round(Percentile(norms.NormPercentScores, percent), 1), Math.Round(rte, 3), fastCorrect, flags);
    }

    /// <summary>Percentile rank: share of the norm group below the score plus half of those tied.</summary>
    public static double Percentile(IReadOnlyList<double> sortedNorms, double score)
    {
        if (sortedNorms.Count == 0) return 0;
        int below = 0, tied = 0;
        foreach (var v in sortedNorms)
        {
            if (v < score - 1e-9) below++;
            else if (Math.Abs(v - score) <= 1e-9) tied++;
        }
        return 100.0 * (below + 0.5 * tied) / sortedNorms.Count;
    }
}
