using Tsuki.Core.Audio;

namespace Tsuki.Tests;

[TestClass]
public sealed class TrackDurationValidatorTests
{
    [TestMethod]
    public void IsPlausible_RejectsDecoderDurationThatImpliesAnUnlikelyBitRate()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.CreateFile("sample.webm");
        using (var stream = File.OpenWrite(path))
        {
            stream.SetLength(5_178_808);
        }

        Assert.IsTrue(TrackDurationValidator.IsPlausible(path, TimeSpan.FromSeconds(337.7)));
        Assert.IsFalse(TrackDurationValidator.IsPlausible(path, TimeSpan.FromSeconds(24_725)));
    }
}
