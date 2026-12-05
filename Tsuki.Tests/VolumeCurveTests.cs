using Tsuki.Core.Audio;

namespace Tsuki.Tests;

[TestClass]
public sealed class VolumeCurveTests
{
    [TestMethod]
    public void ToLinearGain_ClampsEndpointsAndInvalidValues()
    {
        Assert.AreEqual(0f, VolumeCurve.ToLinearGain(double.NaN));
        Assert.AreEqual(0f, VolumeCurve.ToLinearGain(double.NegativeInfinity));
        Assert.AreEqual(0f, VolumeCurve.ToLinearGain(-0.5));
        Assert.AreEqual(0f, VolumeCurve.ToLinearGain(0));
        Assert.AreEqual(1f, VolumeCurve.ToLinearGain(1));
        Assert.AreEqual(1f, VolumeCurve.ToLinearGain(1.5));
        Assert.AreEqual(1f, VolumeCurve.ToLinearGain(double.PositiveInfinity));
    }

    [TestMethod]
    public void ToLinearGain_FollowsLogarithmicTaperAndIsMonotonic()
    {
        var quarter = VolumeCurve.ToLinearGain(0.25);
        var half = VolumeCurve.ToLinearGain(0.5);
        var threeQuarters = VolumeCurve.ToLinearGain(0.75);

        Assert.IsTrue(quarter > 0f && quarter < half);
        Assert.IsTrue(half < threeQuarters && threeQuarters < 1f);
        Assert.IsLessThan(0.5f, half);
        Assert.AreEqual(0.056234132f, half, 0.0001f);
    }
}