using ItemLens.Application.Psychometrics;
using ItemLens.Application.Statistics;

namespace ItemLens.Tests.Unit;

public class StatisticsTests
{
    [Theory]
    [InlineData(0.0, 0.0)]
    [InlineData(0.5, 0.5205)]
    [InlineData(1.0, 0.8427)]
    [InlineData(-1.0, -0.8427)]
    public void Erf_matches_reference_values(double x, double expected) =>
        Assert.Equal(expected, Stats.Erf(x), 4);

    [Fact]
    public void ChiSquare_critical_value_gives_five_percent() =>
        Assert.Equal(0.05, Stats.ChiSquare1PValue(3.841), 3);

    [Fact]
    public void ChiSquare_of_zero_is_not_significant() =>
        Assert.Equal(1.0, Stats.ChiSquare1PValue(0));

    [Fact]
    public void Poisson_upper_tail_matches_hand_calculation()
    {
        // P(X >= 2 | lambda = 1) = 1 - e^-1 - e^-1
        Assert.Equal(1 - 2 * Math.Exp(-1), Stats.PoissonUpperTail(2, 1.0), 9);
        Assert.Equal(1.0, Stats.PoissonUpperTail(0, 3.0));
    }

    [Fact]
    public void Correlation_is_one_for_a_linear_relation_and_zero_without_variance()
    {
        Assert.Equal(1.0, Stats.Correlation(new double[] { 1, 2, 3 }, new double[] { 2, 4, 6 }), 9);
        Assert.Equal(0.0, Stats.Correlation(new double[] { 1, 1, 1 }, new double[] { 2, 4, 6 }));
    }

    [Fact]
    public void Quantile_interpolates_between_order_statistics() =>
        Assert.Equal(2.5, Stats.Quantile(new double[] { 4, 1, 3, 2 }, 0.5), 9);

    [Fact]
    public void Kr20_is_one_when_every_item_ranks_candidates_identically()
    {
        // Each candidate gets every item right or every item wrong.
        var scored = new int[,] { { 1, 1, 1 }, { 0, 0, 0 }, { 1, 1, 1 }, { 0, 0, 0 } };
        Assert.Equal(1.0, Reliability.Kr20(scored, new[] { 0, 1, 2, 3 }, new[] { 0, 1, 2 }), 9);
    }

    [Fact]
    public void Sem_shrinks_as_reliability_rises() =>
        Assert.True(Reliability.Sem(0.9, 5) < Reliability.Sem(0.7, 5));
}
