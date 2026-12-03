using ItemLens.Application.Psychometrics;
using ItemLens.Application.Simulation;

namespace ItemLens.Tests.Unit;

public class PsychometricsTests
{
    [Fact]
    public void Score_marks_matches_against_the_key()
    {
        var responses = new char[,] { { 'A', 'B' }, { 'C', 'B' } };
        var scored = ItemAnalyzer.Score(responses, new[] { 'A', 'B' });
        Assert.Equal(1, scored[0, 0]);
        Assert.Equal(0, scored[1, 0]);
        Assert.Equal(1, scored[1, 1]);
    }

    [Fact]
    public void Score_rejects_a_key_list_of_the_wrong_length() =>
        Assert.Throws<ArgumentException>(() => ItemAnalyzer.Score(new char[2, 3], new[] { 'A' }));

    /// <summary>
    /// 100 candidates. Items 1-3 behave normally: strong candidates (the first 50) get them right.
    /// Item 4 is miskeyed: strong candidates pick C, but the stored key is D, which weak candidates pick.
    /// </summary>
    private static (char[,] Responses, char[] Keys) MiskeyFixture()
    {
        const int n = 100;
        var r = new char[n, 4];
        for (int c = 0; c < n; c++)
        {
            bool strong = c < 50;
            r[c, 0] = strong || c % 4 == 0 ? 'A' : 'B';
            r[c, 1] = strong || c % 3 == 0 ? 'B' : 'C';
            r[c, 2] = strong && c % 5 != 0 ? 'C' : 'D';
            r[c, 3] = strong ? 'C' : 'D';
        }
        return (r, new[] { 'A', 'B', 'C', 'D' });
    }

    [Fact]
    public void Item_analysis_flags_a_miskey_and_suggests_the_real_key()
    {
        var (r, keys) = MiskeyFixture();
        var stats = ItemAnalyzer.Analyze(r, keys, Enumerable.Range(0, 100).ToList());

        Assert.True(stats[3].MiskeySuspected);
        Assert.Equal('C', stats[3].SuggestedKey);
        Assert.True(stats[3].PointBiserial < 0);
        Assert.All(stats.Take(3), s => Assert.False(s.MiskeySuspected));
    }

    [Fact]
    public void Item_analysis_reports_p_values()
    {
        var (r, keys) = MiskeyFixture();
        var stats = ItemAnalyzer.Analyze(r, keys, Enumerable.Range(0, 100).ToList());
        Assert.Equal(0.62, stats[0].PValue, 9); // 50 strong + 12 weak (c = 52, 56, ..., 96)
        Assert.Equal(0.5, stats[3].PValue, 9);
    }

    [Theory]
    [InlineData(-0.5, 0.001, DifCategory.A)]   // small effect, even if significant
    [InlineData(-1.2, 0.001, DifCategory.B)]
    [InlineData(-1.8, 0.001, DifCategory.C)]
    [InlineData(1.8, 0.001, DifCategory.C)]
    [InlineData(-1.8, 0.20, DifCategory.A)]    // large effect but not significant
    public void Ets_classification_follows_the_delta_and_significance_rule(double delta, double p, DifCategory expected) =>
        Assert.Equal(expected, MantelHaenszelDif.Classify(delta, p));

    [Fact]
    public void Mh_finds_no_dif_when_groups_with_equal_scores_answer_alike()
    {
        // Two groups with identical response patterns.
        const int n = 200;
        var scored = new int[n, 5];
        var groups = new CandidateGroup[n];
        for (int c = 0; c < n; c++)
        {
            groups[c] = c % 2 == 0 ? CandidateGroup.Reference : CandidateGroup.Focal;
            int ability = (c / 2) % 6;
            for (int j = 0; j < 5; j++) scored[c, j] = ability > j ? 1 : 0;
        }
        var results = MantelHaenszelDif.Analyze(scored, groups, Enumerable.Range(0, n).ToList());
        Assert.All(results, r => Assert.Equal(DifCategory.A, r.Category));
    }

    [Fact]
    public void Mh_flags_an_item_that_is_harder_for_the_focal_group_at_equal_ability()
    {
        var data = PilotSimulator.Run(new SimulationOptions { Seed = 7, DifShifts = new() { [10] = 1.5 } });
        var scored = ItemAnalyzer.Score(data.Responses, data.ItemTruth.Select(t => t.TrueKey).ToArray());
        var honest = data.Candidates.Where(c => !c.IsRapidGuesser && !c.HasPreknowledge).Select(c => c.Index).ToList();
        var leaked = data.ItemTruth.Where(t => t.IsLeaked).Select(t => t.Position - 1).ToList();

        var result = MantelHaenszelDif.Analyze(scored, data.Groups, honest, leaked)[9];

        Assert.Equal(DifCategory.C, result.Category);
        Assert.True(result.DeltaMH < 0);
        Assert.Equal("Reference", result.Favours);
    }
}
