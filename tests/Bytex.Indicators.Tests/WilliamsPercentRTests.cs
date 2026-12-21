using Bytex.Indicators.Tests.Support;

namespace Bytex.Indicators.Tests;

// Williams %R = (HH - close) / (HH - LL) * -100 over the last period bars, where HH is the highest high and LL the lowest low.
// -100 means the close is at the window low, 0 means it is at the window high.
// A flat window (HH == LL) is reported as the -50 midpoint.
public class WilliamsPercentRTests
{
    [Fact]
    public void Values_match_a_hand_computed_table()
    {
        // period = 3
        // bar  H   L   C    HH  LL   %R
        // 1    10  8   9    -    -    not yet full
        // 2    12  9   11   -    -    not yet full
        // 3    11  7   8    12  7    (8 - 12) / 5 * -100  = -80
        // 4    13  10  13   13  7    (13 - 13) / 6 * -100 = 0
        // 5    12  10  10   13  7    (13 - 10) / 6 * -100 = -50  (3 / 6 = 0.5, times -100)
        WilliamsPercentR willr = new(3);
        willr.Update(Make.Bar(high: 10m, low: 8m, close: 9m));
        willr.Update(Make.Bar(high: 12m, low: 9m, close: 11m));
        Assert.False(willr.IsInitialized);

        willr.Update(Make.Bar(high: 11m, low: 7m, close: 8m));
        Assert.True(willr.IsInitialized);
        Check.Close(-80m, willr.Value);

        willr.Update(Make.Bar(high: 13m, low: 10m, close: 13m));
        Check.Close(0m, willr.Value);

        willr.Update(Make.Bar(high: 12m, low: 10m, close: 10m));
        Check.Close(-50m, willr.Value);
    }

    [Fact]
    public void A_flat_window_reads_as_the_midpoint()
    {
        WilliamsPercentR willr = new(3);
        for (int i = 0; i < 3; i++)
        {
            willr.Update(Make.Bar(high: 5m, low: 5m, close: 5m));
        }

        Check.Close(-50m, willr.Value);
    }

    [Fact]
    public void It_is_not_initialized_before_period_bars()
    {
        WilliamsPercentR willr = new(4);
        for (int i = 1; i <= 3; i++)
        {
            willr.Update(Make.Bar(high: 10m + i, low: 5m, close: 7m));
            Assert.False(willr.IsInitialized, $"bar {i}");
        }
    }

    [Fact]
    public void Reset_clears_the_window()
    {
        WilliamsPercentR willr = new(2);
        willr.Update(Make.Bar(high: 20m, low: 10m, close: 20m));
        willr.Update(Make.Bar(high: 20m, low: 10m, close: 20m));
        willr.Reset();

        Assert.False(willr.IsInitialized);
        Assert.Equal(0m, willr.Value);
    }
}
