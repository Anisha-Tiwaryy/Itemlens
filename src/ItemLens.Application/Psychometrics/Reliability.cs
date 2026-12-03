using ItemLens.Application.Statistics;

namespace ItemLens.Application.Psychometrics;

public static class Reliability
{
    /// <summary>KR-20 internal consistency for dichotomous items.</summary>
    public static double Kr20(int[,] scored, IReadOnlyList<int> rows, IReadOnlyList<int> items)
    {
        int k = items.Count;
        if (k < 2 || rows.Count < 2) return 0;
        double sumPq = 0;
        foreach (int j in items)
        {
            double p = rows.Average(c => (double)scored[c, j]);
            sumPq += p * (1 - p);
        }
        var totals = rows.Select(c => items.Sum(j => (double)scored[c, j])).ToArray();
        double variance = Stats.Variance(totals);
        if (variance == 0) return 0;
        return k / (k - 1.0) * (1 - sumPq / variance);
    }

    /// <summary>Standard error of measurement in raw-score points.</summary>
    public static double Sem(double reliability, double scoreSd) => scoreSd * Math.Sqrt(Math.Max(0, 1 - reliability));
}
