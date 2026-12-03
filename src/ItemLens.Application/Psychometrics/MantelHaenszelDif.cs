using ItemLens.Application.Simulation;
using ItemLens.Application.Statistics;

namespace ItemLens.Application.Psychometrics;

/// <summary>ETS DIF categories: A = negligible, B = slight to moderate, C = moderate to large.</summary>
public enum DifCategory { A, B, C }

public sealed record DifResult(
    int Position, double AlphaMH, double DeltaMH, double ChiSquare, double PValue, DifCategory Category)
{
    /// <summary>Negative delta means the item is harder for the focal group than for equally able reference candidates.</summary>
    public string Favours => Category == DifCategory.A ? "Neither" : DeltaMH < 0 ? "Reference" : "Focal";
}

/// <summary>
/// Mantel-Haenszel differential item functioning. Candidates are matched on total score so that a
/// difference on one item is not just a difference in overall ability between the groups.
/// Uses two-stage purification: items flagged C in stage 1 (and suspected miskeys) are removed
/// from the matching score in stage 2.
/// </summary>
public static class MantelHaenszelDif
{
    public static List<DifResult> Analyze(
        int[,] scored, CandidateGroup[] groups, IReadOnlyList<int> candidateRows, IReadOnlyCollection<int>? excludeFromAnchor = null)
    {
        int k = scored.GetLength(1);
        var excluded = new HashSet<int>(excludeFromAnchor ?? Array.Empty<int>());

        var anchor1 = Enumerable.Range(0, k).Where(j => !excluded.Contains(j)).ToList();
        var stage1 = Enumerable.Range(0, k).Select(j => ForItem(scored, groups, candidateRows, j, anchor1)).ToList();

        var anchor2 = anchor1.Where(j => stage1[j].Category != DifCategory.C).ToList();
        return Enumerable.Range(0, k).Select(j => ForItem(scored, groups, candidateRows, j, anchor2)).ToList();
    }

    /// <summary>MH statistics for one item. The matching score is the anchor total plus the studied item.</summary>
    public static DifResult ForItem(int[,] scored, CandidateGroup[] groups, IReadOnlyList<int> rows, int item, IReadOnlyList<int> anchor)
    {
        // stratum -> [refCorrect, refWrong, focalCorrect, focalWrong]
        var strata = new Dictionary<int, double[]>();
        foreach (int c in rows)
        {
            int match = scored[c, item];
            foreach (int j in anchor) if (j != item) match += scored[c, j];
            if (!strata.TryGetValue(match, out var cell)) strata[match] = cell = new double[4];
            int idx = (groups[c] == CandidateGroup.Reference ? 0 : 2) + (scored[c, item] == 1 ? 0 : 1);
            cell[idx]++;
        }

        double num = 0, den = 0, sumA = 0, sumEA = 0, sumVar = 0;
        foreach (var cell in strata.Values)
        {
            double a = cell[0], b = cell[1], cc = cell[2], d = cell[3];
            double nR = a + b, nF = cc + d, m1 = a + cc, m0 = b + d, t = nR + nF;
            if (t < 2 || nR == 0 || nF == 0) continue;
            num += a * d / t;
            den += b * cc / t;
            sumA += a;
            sumEA += nR * m1 / t;
            sumVar += nR * nF * m1 * m0 / (t * t * (t - 1));
        }

        double alpha = den > 0 && num > 0 ? num / den : 1.0;
        double delta = -2.35 * Math.Log(alpha);
        double chi = sumVar > 0 ? Math.Pow(Math.Max(0, Math.Abs(sumA - sumEA) - 0.5), 2) / sumVar : 0;
        double p = Stats.ChiSquare1PValue(chi);
        return new DifResult(item + 1, alpha, delta, chi, p, Classify(delta, p));
    }

    /// <summary>Simplified ETS rule: C if |delta| >= 1.5 and significant, B if |delta| >= 1.0 and significant, else A.</summary>
    public static DifCategory Classify(double delta, double pValue)
    {
        if (pValue >= 0.05 || Math.Abs(delta) < 1.0) return DifCategory.A;
        return Math.Abs(delta) >= 1.5 ? DifCategory.C : DifCategory.B;
    }
}
