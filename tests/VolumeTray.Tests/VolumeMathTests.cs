using VolumeTray.Core;

namespace VolumeTray.Tests;

public class VolumeMathTests
{
    [Theory]
    [InlineData(0f, 0)]
    [InlineData(1f, 100)]
    [InlineData(0.5f, 50)]
    [InlineData(0.424f, 42)]
    [InlineData(0.425f, 43)]
    [InlineData(0.42f, 42)]     // 0.42f * 100 = 41.99999… must not become 41
    [InlineData(0.05f, 5)]
    [InlineData(-0.1f, 0)]
    [InlineData(1.2f, 100)]
    [InlineData(float.NaN, 0)]
    public void ScalarToPercent_ConvertsAndClamps(float scalar, int expected)
    {
        Assert.Equal(expected, VolumeMath.ScalarToPercent(scalar));
    }

    [Theory]
    [InlineData(0, 0f)]
    [InlineData(100, 1f)]
    [InlineData(42, 0.42f)]
    [InlineData(-5, 0f)]
    [InlineData(150, 1f)]
    public void PercentToScalar_ConvertsAndClamps(int percent, float expected)
    {
        Assert.Equal(expected, VolumeMath.PercentToScalar(percent), 5);
    }

    [Fact]
    public void RoundTrip_AllPercentValuesAreStable()
    {
        for (var p = 0; p <= 100; p++)
        {
            Assert.Equal(p, VolumeMath.ScalarToPercent(VolumeMath.PercentToScalar(p)));
        }
    }

    [Theory]
    [InlineData(50, 5, 55)]
    [InlineData(50, -5, 45)]
    [InlineData(42, 5, 47)]     // no snapping to a grid: exactly +5 percentage points
    [InlineData(97, 5, 100)]    // upper bound
    [InlineData(100, 5, 100)]
    [InlineData(3, -5, 0)]      // lower bound
    [InlineData(0, -5, 0)]
    [InlineData(0, int.MaxValue, 100)]
    [InlineData(100, int.MinValue, 0)]
    public void ApplyStep_ChangesByStepAndClamps(int current, int delta, int expected)
    {
        Assert.Equal(expected, VolumeMath.ApplyStep(current, delta));
    }

    [Fact]
    public void ApplyStep_RepeatedSteps_ReachBoundsWithoutOvershoot()
    {
        var volume = 37;
        for (var i = 0; i < 50; i++) volume = VolumeMath.ApplyStep(volume, 5);
        Assert.Equal(100, volume);

        for (var i = 0; i < 50; i++) volume = VolumeMath.ApplyStep(volume, -5);
        Assert.Equal(0, volume);
    }
}
