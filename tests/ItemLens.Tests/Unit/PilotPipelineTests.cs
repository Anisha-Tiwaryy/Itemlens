using ItemLens.Application.Analysis;
using ItemLens.Application.Integrity;
using ItemLens.Application.Psychometrics;
using ItemLens.Application.Simulation;

namespace ItemLens.Tests.Unit;

/// <summary>End-to-end checks on the demo pilot: each detector against what the simulator planted.</summary>
public class PilotPipelineTests
{
    private static readonly Lazy<(PilotDataset Data, PilotAnalysisResult Result)> Demo = new(() =>
    {
        var data = PilotSimulator.Run();
        return (data, PilotAnalysis.Run(data));
    });

    [Fact]
    public void Simulator_is_deterministic_for_a_seed()
    {
        var a = PilotSimulator.Run(new SimulationOptions { Seed = 11 });
        var b = PilotSimulator.Run(new SimulationOptions { Seed = 11 });
        Assert.Equal(a.Responses[123, 7], b.Responses[123, 7]);
        Assert.Equal(a.Seconds[2000, 30], b.Seconds[2000, 30]);
        Assert.Equal(a.StoredKeys, b.StoredKeys);
    }

    [Fact]
    public void Simulator_stores_a_wrong_key_only_for_planted_miskeys()
    {
        var data = Demo.Value.Data;
        var keys = data.StoredKeys;
        foreach (var t in data.ItemTruth)
            Assert.Equal(t.IsMiskeyed, keys[t.Position - 1] != t.TrueKey);
        Assert.Equal(3000, data.CandidateCount);
    }

    [Fact]
    public void Both_miskeys_are_found_with_the_correct_key()
    {
        var (data, result) = Demo.Value;
        var flagged = result.Items.Where(i => i.MiskeySuspected).ToList();
        Assert.Equal(new[] { 12, 28 }, flagged.Select(i => i.Position).ToArray());
        Assert.All(flagged, i => Assert.Equal(data.ItemTruth[i.Position - 1].TrueKey, i.SuggestedKey));
    }

    [Fact]
    public void Dif_flags_have_no_false_positives_and_find_most_planted_items()
    {
        var (data, result) = Demo.Value;
        var planted = data.ItemTruth.Where(t => t.HasDif).Select(t => t.Position).ToHashSet();
        var flagged = result.Items.Where(i => i.Dif.Category != DifCategory.A).Select(i => i.Position).ToList();
        Assert.All(flagged, p => Assert.Contains(p, planted));
        Assert.True(flagged.Count >= 4);
    }

    [Fact]
    public void Item_favouring_the_focal_group_is_reported_in_that_direction()
    {
        var item36 = Demo.Value.Result.Items.Single(i => i.Position == 36);
        Assert.NotEqual(DifCategory.A, item36.Dif.Category);
        Assert.Equal("Focal", item36.Dif.Favours);
    }

    [Fact]
    public void Every_rapid_guesser_is_flagged_and_no_one_else()
    {
        var (data, result) = Demo.Value;
        var planted = data.Candidates.Where(c => c.IsRapidGuesser).Select(c => c.Index).OrderBy(x => x);
        var flagged = result.Integrity.Candidates.Where(c => c.LowEffort).Select(c => c.Candidate).OrderBy(x => x);
        Assert.Equal(planted, flagged);
    }

    [Fact]
    public void Pre_knowledge_detection_finds_the_leaked_items_and_candidates()
    {
        var (data, result) = Demo.Value;
        var leaked = data.ItemTruth.Where(t => t.IsLeaked).Select(t => t.Position).OrderBy(x => x);
        Assert.Equal(leaked, result.Integrity.CompromisedItems.Select(c => c.Position).OrderBy(x => x));

        var planted = data.Candidates.Where(c => c.HasPreknowledge).Select(c => c.Index).ToHashSet();
        var flagged = result.Integrity.Candidates.Where(c => c.PreknowledgeSuspected).Select(c => c.Candidate).ToList();
        Assert.True(flagged.Count(planted.Contains) >= 24, "at least 24 of 25 planted candidates");
        Assert.True(flagged.Count(c => !planted.Contains(c)) <= 2, "at most 2 false alarms in 3,000");
    }

    [Fact]
    public void Cleaning_the_pilot_raises_reliability()
    {
        var r = Demo.Value.Result.Reliability;
        Assert.True(r.Kr20Cleaned > r.Kr20AsPiloted);
        Assert.InRange(r.Kr20Operational, 0.80, 0.95);
    }

    [Fact]
    public void Every_p1_item_has_a_reason()
    {
        var p1 = Demo.Value.Result.Items.Where(i => i.Priority == ReviewPriority.P1).ToList();
        Assert.NotEmpty(p1);
        Assert.All(p1, i => Assert.NotEmpty(i.Reasons));
    }

    [Fact]
    public void Fast_correct_requires_a_correct_answer_and_an_unusually_short_time()
    {
        var norm = new ItemTimingNorm(1, 30, 3, Math.Log(30), 0.3, 0.5);
        Assert.True(IntegrityAnalyzer.IsFastCorrect(norm, correct: true, secondsTaken: 8, candidatePace: 0));
        Assert.False(IntegrityAnalyzer.IsFastCorrect(norm, correct: false, secondsTaken: 8, candidatePace: 0));
        Assert.False(IntegrityAnalyzer.IsFastCorrect(norm, correct: true, secondsTaken: 25, candidatePace: 0));
        // A naturally fast candidate (pace well below average) is not penalised for being fast.
        Assert.False(IntegrityAnalyzer.IsFastCorrect(norm, correct: true, secondsTaken: 8, candidatePace: Math.Log(8.0 / 30)));
        // Rapid guesses are handled by the effort check, not here.
        Assert.False(IntegrityAnalyzer.IsFastCorrect(norm, correct: true, secondsTaken: 2, candidatePace: 0));
    }
}
