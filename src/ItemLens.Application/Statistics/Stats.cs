namespace ItemLens.Application.Statistics;

/// <summary>Small numeric helpers. Kept dependency-free so the psychometrics can be unit tested in isolation.</summary>
public static class Stats
{
    public static double Mean(IReadOnlyList<double> xs)
    {
        if (xs.Count == 0) throw new ArgumentException("Cannot take the mean of an empty list.", nameof(xs));
        double s = 0;
        for (int i = 0; i < xs.Count; i++) s += xs[i];
        return s / xs.Count;
    }

    /// <summary>Population variance (divides by n), matching the KR-20 convention.</summary>
    public static double Variance(IReadOnlyList<double> xs)
    {
        double m = Mean(xs), s = 0;
        for (int i = 0; i < xs.Count; i++) s += (xs[i] - m) * (xs[i] - m);
        return s / xs.Count;
    }

    public static double StdDev(IReadOnlyList<double> xs) => Math.Sqrt(Variance(xs));

    /// <summary>Pearson correlation. Returns 0 when either series has no variance.</summary>
    public static double Correlation(IReadOnlyList<double> x, IReadOnlyList<double> y)
    {
        if (x.Count != y.Count) throw new ArgumentException("Series must be the same length.");
        if (x.Count < 2) return 0;
        double mx = Mean(x), my = Mean(y), sxy = 0, sxx = 0, syy = 0;
        for (int i = 0; i < x.Count; i++)
        {
            double dx = x[i] - mx, dy = y[i] - my;
            sxy += dx * dy; sxx += dx * dx; syy += dy * dy;
        }
        if (sxx == 0 || syy == 0) return 0;
        return sxy / Math.Sqrt(sxx * syy);
    }

    /// <summary>Value at quantile q (0..1) using linear interpolation between order statistics.</summary>
    public static double Quantile(IReadOnlyList<double> xs, double q)
    {
        if (xs.Count == 0) throw new ArgumentException("Empty list.", nameof(xs));
        var sorted = xs.OrderBy(v => v).ToArray();
        double pos = q * (sorted.Length - 1);
        int lo = (int)Math.Floor(pos), hi = (int)Math.Ceiling(pos);
        return sorted[lo] + (sorted[hi] - sorted[lo]) * (pos - lo);
    }

    /// <summary>Error function (Abramowitz and Stegun 7.1.26, max error about 1.5e-7).</summary>
    public static double Erf(double x)
    {
        double sign = Math.Sign(x);
        x = Math.Abs(x);
        const double a1 = 0.254829592, a2 = -0.284496736, a3 = 1.421413741, a4 = -1.453152027, a5 = 1.061405429, p = 0.3275911;
        double t = 1.0 / (1.0 + p * x);
        double y = 1.0 - (((((a5 * t + a4) * t) + a3) * t + a2) * t + a1) * t * Math.Exp(-x * x);
        return sign * y;
    }

    /// <summary>Upper-tail p-value of a chi-square statistic with 1 degree of freedom.</summary>
    public static double ChiSquare1PValue(double chi2)
    {
        if (chi2 <= 0) return 1.0;
        return 1.0 - Erf(Math.Sqrt(chi2 / 2.0));
    }

    /// <summary>P(X >= k) for X ~ Poisson(lambda).</summary>
    public static double PoissonUpperTail(int k, double lambda)
    {
        if (k <= 0) return 1.0;
        double term = Math.Exp(-lambda), cdf = term;
        for (int i = 1; i < k; i++)
        {
            term *= lambda / i;
            cdf += term;
        }
        return Math.Max(0.0, 1.0 - cdf);
    }

    /// <summary>Standard normal draw (Box-Muller).</summary>
    public static double NextGaussian(this Random rng, double mean = 0, double sd = 1)
    {
        double u1 = 1.0 - rng.NextDouble(), u2 = rng.NextDouble();
        return mean + sd * Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
    }

    public static double NextUniform(this Random rng, double lo, double hi) => lo + (hi - lo) * rng.NextDouble();
}
