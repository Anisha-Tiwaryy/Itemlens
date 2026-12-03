using ItemLens.Application.Statistics;

namespace ItemLens.Application.Integrity;

/// <summary>Response-time norms for one item, learned from the pilot and reused to check live attempts.</summary>
public sealed record ItemTimingNorm(int Position, double MeanSeconds, double RapidThresholdSeconds, double MeanLogTime, double ResidualSdLogTime, double PValue);

public sealed record CandidateIntegrity(
    int Candidate, double ResponseTimeEffort, int RapidResponses, int FastCorrectCount, double FastCorrectPValue,
    bool LowEffort, bool PreknowledgeSuspected);

public sealed record CompromisedItem(int Position, double FlaggedFastCorrectRate, double PopulationFastCorrectRate);

public sealed class IntegrityReport
{
    public required IReadOnlyList<ItemTimingNorm> Norms { get; init; }
    public required IReadOnlyList<CandidateIntegrity> Candidates { get; init; }
    public required IReadOnlyList<CompromisedItem> CompromisedItems { get; init; }
    public required double FastCorrectBaselineRate { get; init; }
}

/// <summary>
/// Two integrity checks that use response times, not just answers:
/// 1. Rapid guessing (low effort): a response faster than 10% of the item's mean time (NT10, capped
///    at 10 s) counts as a rapid guess. Response-time effort (RTE) is the share of responses that are not
///    rapid guesses; RTE below 0.90 flags the candidate.
/// 2. Pre-knowledge: a "fast-correct" response is correct and at least 2 residual SDs faster than expected
///    for that item and that candidate's own pace, on an item that is not trivially easy. A candidate with
///    far more fast-correct responses than the population baseline (Poisson tail p &lt; 0.001) is flagged,
///    and items that most flagged candidates answered fast and correctly are reported as possibly leaked.
/// </summary>
public static class IntegrityAnalyzer
{
    public const double RteThreshold = 0.90;
    public const double FastZ = -2.0;
    public const double MaxPValueForFastCorrect = 0.95;
    public const double PreknowledgeAlpha = 0.001;

    public static IntegrityReport Analyze(char[,] responses, double[,] seconds, char[] keys)
    {
        int n = responses.GetLength(0), k = responses.GetLength(1);

        // Pass 1: rapid-guess thresholds per item.
        var threshold = new double[k];
        var meanSec = new double[k];
        for (int j = 0; j < k; j++)
        {
            double s = 0;
            for (int c = 0; c < n; c++) s += seconds[c, j];
            meanSec[j] = s / n;
            threshold[j] = Math.Min(10.0, 0.10 * meanSec[j]);
        }

        // Pass 2: log-time item means and candidate pace, from non-rapid responses only.
        var meanLog = new double[k];
        for (int j = 0; j < k; j++)
        {
            var logs = new List<double>();
            for (int c = 0; c < n; c++) if (seconds[c, j] >= threshold[j]) logs.Add(Math.Log(seconds[c, j]));
            meanLog[j] = logs.Count > 0 ? Stats.Mean(logs) : 0;
        }
        var pace = new double[n];
        for (int c = 0; c < n; c++)
        {
            double s = 0; int m = 0;
            for (int j = 0; j < k; j++)
                if (seconds[c, j] >= threshold[j]) { s += Math.Log(seconds[c, j]) - meanLog[j]; m++; }
            pace[c] = m > 0 ? s / m : 0;
        }

        // Pass 3: residual SD per item and item p-values.
        var residualSd = new double[k];
        var pValue = new double[k];
        for (int j = 0; j < k; j++)
        {
            var res = new List<double>();
            int correct = 0;
            for (int c = 0; c < n; c++)
            {
                if (responses[c, j] == keys[j]) correct++;
                if (seconds[c, j] >= threshold[j]) res.Add(Math.Log(seconds[c, j]) - meanLog[j] - pace[c]);
            }
            residualSd[j] = res.Count > 1 ? Math.Max(0.05, Stats.StdDev(res)) : 1;
            pValue[j] = (double)correct / n;
        }

        var norms = Enumerable.Range(0, k)
            .Select(j => new ItemTimingNorm(j + 1, meanSec[j], threshold[j], meanLog[j], residualSd[j], pValue[j]))
            .ToList();

        // Pass 4: per-candidate events.
        var fastCorrect = new bool[n, k];
        var counts = new int[n];
        var rapid = new int[n];
        for (int c = 0; c < n; c++)
        {
            for (int j = 0; j < k; j++)
            {
                if (seconds[c, j] < threshold[j]) { rapid[c]++; continue; }
                if (IsFastCorrect(norms[j], responses[c, j] == keys[j], seconds[c, j], pace[c]))
                {
                    fastCorrect[c, j] = true;
                    counts[c]++;
                }
            }
        }

        var effortful = Enumerable.Range(0, n).Where(c => 1.0 - (double)rapid[c] / k >= RteThreshold).ToList();
        double baseline = effortful.Count > 0 ? effortful.Average(c => (double)counts[c]) : 0;

        var candidates = new List<CandidateIntegrity>(n);
        for (int c = 0; c < n; c++)
        {
            double rte = 1.0 - (double)rapid[c] / k;
            double p = Stats.PoissonUpperTail(counts[c], baseline);
            candidates.Add(new CandidateIntegrity(c, rte, rapid[c], counts[c], p, rte < RteThreshold, rte >= RteThreshold && p < PreknowledgeAlpha));
        }

        // Items that flagged candidates answered fast and correctly far more often than everyone else.
        var flagged = candidates.Where(x => x.PreknowledgeSuspected).Select(x => x.Candidate).ToList();
        var compromised = new List<CompromisedItem>();
        if (flagged.Count > 0)
        {
            for (int j = 0; j < k; j++)
            {
                double flaggedRate = flagged.Average(c => fastCorrect[c, j] ? 1.0 : 0.0);
                double popRate = effortful.Where(c => !flagged.Contains(c)).Average(c => fastCorrect[c, j] ? 1.0 : 0.0);
                if (flaggedRate >= 0.5 && flaggedRate >= 10 * Math.Max(popRate, 0.005))
                    compromised.Add(new CompromisedItem(j + 1, flaggedRate, popRate));
            }
        }

        return new IntegrityReport { Norms = norms, Candidates = candidates, CompromisedItems = compromised, FastCorrectBaselineRate = baseline };
    }

    public static bool IsFastCorrect(ItemTimingNorm norm, bool correct, double secondsTaken, double candidatePace)
    {
        if (!correct || norm.PValue >= MaxPValueForFastCorrect || secondsTaken < norm.RapidThresholdSeconds) return false;
        double z = (Math.Log(secondsTaken) - norm.MeanLogTime - candidatePace) / norm.ResidualSdLogTime;
        return z < FastZ;
    }
}
