using ItemLens.Application.Statistics;
using ItemLens.Domain;

namespace ItemLens.Application.Simulation;

public enum CandidateGroup { Reference = 0, Focal = 1 }

/// <summary>What the simulator planted in an item. Used only to score the detectors, never by them.</summary>
public sealed record ItemTruth(
    int Position, double Discrimination, double Difficulty, double Guessing,
    double FocalDifficultyShift, bool IsMiskeyed, char TrueKey, bool IsLeaked, double TimeIntensity)
{
    public bool HasDif => Math.Abs(FocalDifficultyShift) > 0;
}

public sealed record CandidateTruth(int Index, CandidateGroup Group, double Ability, double Speed, bool IsRapidGuesser, bool HasPreknowledge);

/// <summary>A pilot sitting: every candidate's chosen option and response time on every item.</summary>
public sealed class PilotDataset
{
    public required Assessment Assessment { get; init; }
    public required IReadOnlyList<ItemTruth> ItemTruth { get; init; }
    public required IReadOnlyList<CandidateTruth> Candidates { get; init; }
    public required char[,] Responses { get; init; }
    public required double[,] Seconds { get; init; }

    public int CandidateCount => Candidates.Count;
    public int ItemCount => ItemTruth.Count;
    public char[] StoredKeys => Assessment.Items.OrderBy(i => i.Position).Select(i => i.Key).ToArray();
    public CandidateGroup[] Groups => Candidates.Select(c => c.Group).ToArray();
}

public sealed class SimulationOptions
{
    public int Seed { get; init; } = 2026;
    public int ItemCount { get; init; } = 40;
    public int ReferenceCandidates { get; init; } = 2000;
    public int FocalCandidates { get; init; } = 1000;
    public int RapidGuessers { get; init; } = 90;
    public int PreknowledgeCandidates { get; init; } = 25;

    /// <summary>Items that are harder (positive) or easier (negative) for the focal group at equal ability.</summary>
    public Dictionary<int, double> DifShifts { get; init; } = new() { [7] = 0.9, [15] = 0.9, [23] = 0.9, [31] = 0.9, [36] = -0.8 };
    public int[] MiskeyedPositions { get; init; } = { 12, 28 };
    public int[] LeakedPositions { get; init; } = { 3, 9, 17, 21, 26, 34, 38, 40 };
    public int TooEasyPosition { get; init; } = 5;
}

/// <summary>
/// Simulates a pilot of a numerical reasoning test with a 3PL item response model and a lognormal
/// response-time model, then plants known problems: differential item functioning, miskeyed items,
/// low-effort rapid guessing and pre-knowledge of a leaked item subset.
/// </summary>
public static class PilotSimulator
{
    public static PilotDataset Run(SimulationOptions? options = null)
    {
        var o = options ?? new SimulationOptions();
        var rng = new Random(o.Seed);
        var assessment = new Assessment
        {
            Id = new Guid("8a7f2a52-9c1e-4c55-a3f4-2b1d6f0e7c11"),
            Code = "NUM-01",
            Title = "Numerical Reasoning (Pilot Form A)",
            TimeLimitMinutes = 30,
        };

        var bank = ItemBankGenerator.Generate(assessment.Id, o.ItemCount, rng);
        var truths = new List<ItemTruth>();
        foreach (var (item, trueKey) in bank)
        {
            int pos = item.Position;
            double a = rng.NextUniform(0.8, 2.0);
            double b = Math.Clamp(rng.NextGaussian(0, 0.9), -1.8, 1.8);
            if (pos == o.TooEasyPosition) b = -3.0;
            bool miskeyed = o.MiskeyedPositions.Contains(pos);
            if (miskeyed)
            {
                // Store a wrong key: one of the distractors.
                var wrong = Item.OptionLabels.Where(l => l != trueKey).ToArray();
                item.Key = wrong[rng.Next(wrong.Length)];
            }
            truths.Add(new ItemTruth(pos, a, b, 0.2, o.DifShifts.GetValueOrDefault(pos), miskeyed, trueKey,
                o.LeakedPositions.Contains(pos), rng.NextGaussian(3.3, 0.25)));
            assessment.Items.Add(item);
        }

        int n = o.ReferenceCandidates + o.FocalCandidates;
        var order = Enumerable.Range(0, n).OrderBy(_ => rng.Next()).ToArray();
        var rapid = new HashSet<int>(order.Take(o.RapidGuessers));
        var preknow = new HashSet<int>(order.Skip(o.RapidGuessers).Take(o.PreknowledgeCandidates));

        var candidates = new List<CandidateTruth>(n);
        for (int c = 0; c < n; c++)
        {
            var group = c < o.ReferenceCandidates ? CandidateGroup.Reference : CandidateGroup.Focal;
            candidates.Add(new CandidateTruth(c, group, rng.NextGaussian(), rng.NextGaussian(0, 0.25), rapid.Contains(c), preknow.Contains(c)));
        }

        var responses = new char[n, o.ItemCount];
        var seconds = new double[n, o.ItemCount];
        for (int c = 0; c < n; c++)
        {
            var cand = candidates[c];
            double rapidRate = cand.IsRapidGuesser ? rng.NextUniform(0.3, 0.7) : 0;
            for (int j = 0; j < o.ItemCount; j++)
            {
                var t = truths[j];
                if (cand.IsRapidGuesser && rng.NextDouble() < rapidRate)
                {
                    responses[c, j] = Item.OptionLabels[rng.Next(4)];
                    seconds[c, j] = rng.NextUniform(0.6, 2.8);
                    continue;
                }
                if (cand.HasPreknowledge && t.IsLeaked)
                {
                    responses[c, j] = rng.NextDouble() < 0.97 ? t.TrueKey : Distractor(t.TrueKey, rng);
                    seconds[c, j] = Math.Exp(t.TimeIntensity - 1.6 + rng.NextGaussian(0, 0.3));
                    continue;
                }
                double b = t.Difficulty + (cand.Group == CandidateGroup.Focal ? t.FocalDifficultyShift : 0);
                double p = t.Guessing + (1 - t.Guessing) / (1 + Math.Exp(-1.7 * t.Discrimination * (cand.Ability - b)));
                responses[c, j] = rng.NextDouble() < p ? t.TrueKey : Distractor(t.TrueKey, rng);
                seconds[c, j] = Math.Exp(t.TimeIntensity - cand.Speed + rng.NextGaussian(0, 0.3));
            }
        }

        return new PilotDataset { Assessment = assessment, ItemTruth = truths, Candidates = candidates, Responses = responses, Seconds = seconds };
    }

    /// <summary>Wrong answers lean towards one attractive distractor, as real wrong answers do.</summary>
    private static char Distractor(char trueKey, Random rng)
    {
        var wrong = Item.OptionLabels.Where(l => l != trueKey).ToArray();
        double u = rng.NextDouble();
        return u < 0.5 ? wrong[0] : u < 0.75 ? wrong[1] : wrong[2];
    }
}
