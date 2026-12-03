using ItemLens.Domain;

namespace ItemLens.Application.Simulation;

/// <summary>
/// Generates numerical reasoning items from templates. Every answer is computed, so the true key of
/// each item is known and any key stored wrongly later (a miskey) can be checked against it.
/// </summary>
public static class ItemBankGenerator
{
    private delegate (string Stem, int Answer, int[] Distractors) Template(Random rng);

    private static readonly Template[] Templates =
    {
        rng =>
        {
            int perHour = rng.Next(12, 41), h = rng.Next(3, 9), h2 = rng.Next(5, 13);
            if (h2 == h) h2++;
            int answer = perHour * h2;
            return ($"A claims team processes {perHour * h} claims in {h} hours. At the same rate, how many claims can it process in {h2} hours?",
                answer, new[] { perHour * h + h2, answer - perHour, answer + perHour });
        },
        rng =>
        {
            int from = rng.Next(4, 21) * 100, pct = rng.Next(1, 9) * 5;
            int to = from + from * pct / 100;
            return ($"A client's annual premium rose from INR {from:N0} to INR {to:N0}. What is the percentage increase?",
                pct, new[] { (to - from) * 100 / to, pct + 5, pct * 2 });
        },
        rng =>
        {
            int r1 = rng.Next(2, 6), r2 = r1 + rng.Next(1, 5), unit = rng.Next(5, 21) * 100;
            int pool = (r1 + r2) * unit;
            return ($"A bonus pool of INR {pool:N0} is split between two teams in the ratio {r1}:{r2}. How much does the larger share receive?",
                r2 * unit, new[] { r1 * unit, pool / 2, r2 * unit + unit });
        },
        rng =>
        {
            int[] s = Enumerable.Range(0, 5).Select(_ => rng.Next(55, 96)).ToArray();
            int rem = s.Sum() % 5;
            s[4] -= rem; // make the mean a whole number
            int mean = s.Sum() / 5;
            return ($"Five candidates scored {string.Join(", ", s)} on a test. What is their mean score?",
                mean, new[] { mean + 2, mean - 3, mean + 5 });
        },
        rng =>
        {
            int a = rng.Next(2, 10), d = rng.Next(2, 6);
            int[] seq = { a, a + d, a + 3 * d, a + 6 * d, a + 10 * d };
            int answer = a + 15 * d;
            return ($"What number comes next in the series {string.Join(", ", seq)}, ...?",
                answer, new[] { a + 14 * d, a + 14 * d + d * 2 + 1, answer + d });
        },
        rng =>
        {
            int principal = rng.Next(5, 31) * 1000, rate = rng.Next(3, 9), years = rng.Next(2, 6);
            int answer = principal * rate * years / 100;
            return ($"A deposit of INR {principal:N0} earns {rate}% simple interest a year. How much interest does it earn in {years} years?",
                answer, new[] { principal * rate / 100, answer + principal * rate / 100, principal * rate * years / 10 });
        },
        rng =>
        {
            int speed = rng.Next(3, 10) * 10, mins = rng.Next(2, 9) * 15;
            int dist = speed * mins / 60;
            return ($"A field auditor drives {dist} km at a steady {speed} km/h. How many minutes does the trip take?",
                mins, new[] { mins + 15, dist * 60 / (speed + 10), speed });
        },
        rng =>
        {
            int n = rng.Next(4, 21) * 20, pct = rng.Next(3, 19) * 5;
            int answer = n * pct / 100;
            return ($"Of {n} applicants, {pct}% passed the online assessment. How many applicants passed?",
                answer, new[] { n - answer, answer + 10, pct });
        },
    };

    /// <summary>Builds <paramref name="count"/> items and returns each with its true (computed) key.</summary>
    public static List<(Item Item, char TrueKey)> Generate(Guid assessmentId, int count, Random rng)
    {
        var result = new List<(Item, char)>(count);
        for (int pos = 1; pos <= count; pos++)
        {
            var template = Templates[(pos - 1) % Templates.Length];
            var (stem, answer, distractors) = template(rng);
            var options = BuildDistinctOptions(answer, distractors, rng);
            int correctIndex = rng.Next(4);
            (options[0], options[correctIndex]) = (options[correctIndex], options[0]);
            var item = new Item
            {
                Id = pos,
                AssessmentId = assessmentId,
                Position = pos,
                Stem = stem,
                OptionA = options[0].ToString("N0"),
                OptionB = options[1].ToString("N0"),
                OptionC = options[2].ToString("N0"),
                OptionD = options[3].ToString("N0"),
                Key = Item.OptionLabels[correctIndex],
            };
            result.Add((item, item.Key));
        }
        return result;
    }

    /// <summary>Correct answer first, then three distinct positive distractors.</summary>
    private static int[] BuildDistinctOptions(int answer, int[] distractors, Random rng)
    {
        var set = new List<int> { answer };
        foreach (var d in distractors)
            if (d > 0 && !set.Contains(d)) set.Add(d);
        int step = Math.Max(1, answer / 10);
        while (set.Count < 4)
        {
            int candidate = answer + step * (rng.Next(2) == 0 ? -1 : 1) * rng.Next(1, 4);
            if (candidate > 0 && !set.Contains(candidate)) set.Add(candidate);
        }
        return set.Take(4).ToArray();
    }
}
