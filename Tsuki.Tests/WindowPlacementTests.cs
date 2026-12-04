using Avalonia;


using Tsuki.Features.Player;

namespace Tsuki.Tests;

[TestClass]
public sealed class WindowPlacementTests
{
    [TestMethod]
    public void IsSizeValid_UsesTheConfiguredMinimumBounds()
    {
        Assert.IsTrue(WindowPlacement.IsSizeValid(520, 460, 520, 460));
        Assert.IsFalse(WindowPlacement.IsSizeValid(519, 460, 520, 460));
        Assert.IsFalse(WindowPlacement.IsSizeValid(520, 459, 520, 460));
    }

    [TestMethod]
    public void IntersectsAnyWorkingArea_RejectsOffScreenBounds()
    {
        PixelRect[] workingAreas = [new PixelRect(0, 0, 1920, 1080)];

        Assert.IsTrue(WindowPlacement.IntersectsAnyWorkingArea(
            new PixelRect(100, 100, 720, 600),
            workingAreas));
        Assert.IsFalse(WindowPlacement.IntersectsAnyWorkingArea(
            new PixelRect(5000, 5000, 720, 600),
            workingAreas));
    }

    [TestMethod]
    public void IntersectsAnyWorkingArea_AcceptsBoundsOnAnyConnectedScreen()
    {
        PixelRect[] workingAreas =
        [
            new PixelRect(0, 0, 1920, 1080),
            new PixelRect(1920, 0, 1920, 1080),
        ];

        Assert.IsTrue(WindowPlacement.IntersectsAnyWorkingArea(
            new PixelRect(2000, 100, 720, 600),
            workingAreas));
    }
}