using ItemLens.Application.Statistics;
using ItemLens.Domain;

namespace ItemLens.Application.Psychometrics;

public sealed record OptionStat(char Option, double ShareUpper, double ShareLower, double ShareAll)
{
    /// <summary>Upper-lower discrimination of this option: positive means strong candidates prefer it.</summary>
    public double Discrimination => ShareUpper - ShareLower;
}

public sealed record ItemStat(
    int Position, char StoredKey, int Responses, double PValue, double PointBiserial,
    IReadOnlyList<OptionStat> Options, bool MiskeySuspected, char? SuggestedKey);

/// <summary>
/// Classical test theory item analysis: difficulty (p-value), corrected point-biserial discrimination
/// and distractor analysis on the upper and lower 27% of candidates by total score.
/// </summary>
public static class ItemAnalyzer
{
    public const double GroupFraction = 0.27;

    /// <summary>Scores responses against keys: 1 if the chosen option matches the key, else 0.</summary>
    public static int[,] Score(char[,] responses, char[] keys)
    {
        int n = responses.GetLength(0), k = responses.GetLength(1);
        if (keys.Length != k) throw new ArgumentException("One key is needed per item.", nameof(keys));
        var s = new int[n, k];
        for (int c = 0; c < n; c++)
            for (int j = 0; j < k; j++)
                s[c, j] = responses[c, j] == keys[j] ? 1 : 0;
        return s;
    }

    public static double[] Totals(int[,] scored, IReadOnlyList<int>? itemSubset = null)
    {
        int n = scored.GetLength(0), k = scored.GetLength(1);
        var items = itemSubset ?? Enumerable.Range(0, k).ToArray();
        var t = new double[n];
        for (int c = 0; c < n; c++)
            foreach (int j in items) t[c] += scored[c, j];
        return t;
    }

    /// <param name="candidateRows">Rows to include (for example after effort filtering).</param>
    public static List<ItemStat> Analyze(char[,] responses, char[] keys, IReadOnlyList<int> candidateRows)
    {
        int k = keys.Length;
        var scored = Score(responses, keys);
        var totals = Totals(scored);

        // Upper and lower groups by total score among included candidates.
        var ranked = candidateRows.OrderByDescending(c => totals[c]).ToArray();
        int g = Math.Max(1, (int)Math.Round(ranked.Length * GroupFraction));
        var upper = ranked.Take(g).ToArray();
        var lower = ranked.Skip(ranked.Length - g).ToArray();

        var stats = new List<ItemStat>(k);
        for (int j = 0; j < k; j++)
        {
            var item = new double[candidateRows.Count];
            var rest = new double[candidateRows.Count];
            for (int i = 0; i < candidateRows.Count; i++)
            {
                int c = candidateRows[i];
                item[i] = scored[c, j];
                rest[i] = totals[c] - scored[c, j];
            }
            double p = Stats.Mean(item);
            double rpb = Stats.Correlation(item, rest);

            var options = Item.OptionLabels.Select(opt => new OptionStat(
                opt,
                Share(responses, upper, j, opt),
                Share(responses, lower, j, opt),
                Share(responses, candidateRows, j, opt))).ToList();

            // A miskey shows up as a key that weak candidates choose more than strong ones,
            // while one distractor attracts the strong candidates.
            var keyStat = options.First(o => o.Option == keys[j]);
            var bestDistractor = options.Where(o => o.Option != keys[j]).OrderByDescending(o => o.Discrimination).First();
            bool miskey = keyStat.Discrimination <= 0 && bestDistractor.Discrimination > 0.10;

            stats.Add(new ItemStat(j + 1, keys[j], candidateRows.Count, p, rpb, options, miskey, miskey ? bestDistractor.Option : null));
        }
        return stats;
    }

    private static double Share(char[,] responses, IReadOnlyList<int> rows, int item, char option)
    {
        if (rows.Count == 0) return 0;
        int hits = 0;
        foreach (int c in rows) if (responses[c, item] == option) hits++;
        return (double)hits / rows.Count;
    }
}
