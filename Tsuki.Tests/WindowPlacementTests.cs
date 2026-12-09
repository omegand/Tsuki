using Avalonia;
using Avalonia.Controls;

using Tsuki.Core.Settings;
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
        Assert.IsFalse(WindowPlacement.IsSizeValid(double.NaN, 600, 520, 460));
        Assert.IsFalse(WindowPlacement.IsSizeValid(800, double.PositiveInfinity, 520, 460));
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

    [TestMethod]
    public void ResolvePosition_RestoresTargetPositionOnSecondaryMonitor()
    {
        var screens = CreateScreens();

        var position = WindowPlacement.ResolvePosition(
            new WindowSettings(800, 600, 2000, 100),
            new Size(800, 600),
            screens,
            fallbackScaling: 1);

        Assert.AreEqual(new PixelPoint(2000, 100), position);
    }

    [TestMethod]
    public void ResolvePosition_RejectsOffScreenPositionsAndNonFiniteValues()
    {
        var screens = CreateScreens();

        Assert.IsNull(WindowPlacement.ResolvePosition(
            new WindowSettings(800, 600, 9000, 9000),
            new Size(800, 600),
            screens,
            fallbackScaling: 1));
        Assert.IsNull(WindowPlacement.ResolvePosition(
            new WindowSettings(800, 600, double.NaN, 100),
            new Size(800, 600),
            screens,
            fallbackScaling: 1));
        Assert.IsNull(WindowPlacement.ResolvePosition(
            new WindowSettings(800, 600, 100, double.PositiveInfinity),
            new Size(800, 600),
            screens,
            fallbackScaling: 1));
    }

    [TestMethod]
    public void GetScalingForPosition_UsesTheScreenContainingThePointThenFallsBack()
    {
        var screens = CreateScreens();

        Assert.AreEqual(1, WindowPlacement.GetScalingForPosition(
            new PixelPoint(100, 100), screens, fallbackScaling: 1.5));
        Assert.AreEqual(2, WindowPlacement.GetScalingForPosition(
            new PixelPoint(2000, 100), screens, fallbackScaling: 1.5));
        Assert.AreEqual(1.5, WindowPlacement.GetScalingForPosition(
            new PixelPoint(9000, 9000), screens, fallbackScaling: 1.5));
    }

    [TestMethod]
    public void ResolvePosition_UsesFallbackScalingForPositionsOutsideEveryScreen()
    {
        var screens = CreateScreens();
        var settings = new WindowSettings(800, 600, 100, -700);

        Assert.IsNull(WindowPlacement.ResolvePosition(
            settings,
            new Size(800, 600),
            screens,
            fallbackScaling: 1));
        Assert.AreEqual(
            new PixelPoint(100, -700),
            WindowPlacement.ResolvePosition(
                settings,
                new Size(800, 600),
                screens,
                fallbackScaling: 1.5));
    }

    [TestMethod]
    public void ResolveBoundsToPersist_OnlyCapturesNormalWindowState()
    {
        var clientSize = new Size(900, 700);
        var frameSize = new Size(900, 700);
        var position = new PixelPoint(30, 40);

        var normal = WindowPlacement.ResolveBoundsToPersist(
            WindowState.Normal, clientSize, frameSize, position);
        var maximized = WindowPlacement.ResolveBoundsToPersist(
            WindowState.Maximized, clientSize, frameSize, position);
        var minimized = WindowPlacement.ResolveBoundsToPersist(
            WindowState.Minimized, clientSize, frameSize, position);

        Assert.AreEqual(new WindowSettings(900, 700, 30, 40), normal);
        Assert.IsNull(maximized);
        Assert.IsNull(minimized);
    }

    [TestMethod]
    public void ResolveBoundsToPersist_FallsBackToFrameSizeWhenClientSizeIsInvalid()
    {
        var fallback = WindowPlacement.ResolveBoundsToPersist(
            WindowState.Normal,
            new Size(double.NaN, 0),
            new Size(720, 600),
            new PixelPoint(10, 20));
        var invalid = WindowPlacement.ResolveBoundsToPersist(
            WindowState.Normal,
            new Size(double.NaN, double.PositiveInfinity),
            new Size(double.NaN, 0),
            new PixelPoint(10, 20));

        Assert.AreEqual(new WindowSettings(720, 600, 10, 20), fallback);
        Assert.IsNull(invalid);
    }

    [TestMethod]
    public void ResolveSettingsToPersist_CapturesCurrentBoundsWhenNormal()
    {
        var settings = WindowPlacement.ResolveSettingsToPersist(
            WindowState.Normal,
            new Size(900, 700),
            new Size(720, 600),
            new PixelPoint(30, 40),
            new WindowSettings(800, 650, 10, 20, IsMaximized: true));

        Assert.AreEqual(
            new WindowSettings(900, 700, 30, 40, IsMaximized: false),
            settings);
    }

    [TestMethod]
    public void ResolveSettingsToPersist_PrefersFrameSizeWhenNormalClientSizeIsInvalid()
    {
        var settings = WindowPlacement.ResolveSettingsToPersist(
            WindowState.Normal,
            new Size(double.NaN, 0),
            new Size(720, 600),
            new PixelPoint(10, 20),
            lastNormalBounds: null);

        Assert.AreEqual(
            new WindowSettings(720, 600, 10, 20, IsMaximized: false),
            settings);
    }

    [TestMethod]
    public void ResolveSettingsToPersist_IgnoresMaximizedBoundsAndKeepsNormalBounds()
    {
        var lastNormalBounds = new WindowSettings(800, 650, 10, 20);

        var settings = WindowPlacement.ResolveSettingsToPersist(
            WindowState.Maximized,
            new Size(1920, 1040),
            new Size(1920, 1040),
            new PixelPoint(-8, -8),
            lastNormalBounds);

        Assert.AreEqual(
            new WindowSettings(800, 650, 10, 20, IsMaximized: true),
            settings);
    }

    [TestMethod]
    public void ResolveSettingsToPersist_IgnoresMinimizedBoundsAndClearsMaximized()
    {
        var lastNormalBounds = new WindowSettings(800, 650, 10, 20, IsMaximized: true);

        var settings = WindowPlacement.ResolveSettingsToPersist(
            WindowState.Minimized,
            new Size(0, 0),
            new Size(0, 0),
            new PixelPoint(-32000, -32000),
            lastNormalBounds);

        Assert.AreEqual(
            new WindowSettings(800, 650, 10, 20, IsMaximized: false),
            settings);
    }

    [TestMethod]
    public void ResolveSettingsToPersist_ReturnsNullWithoutNormalBoundsForNonNormalStates()
    {
        Assert.IsNull(WindowPlacement.ResolveSettingsToPersist(
            WindowState.Maximized,
            new Size(1920, 1040),
            new Size(1920, 1040),
            new PixelPoint(-8, -8),
            lastNormalBounds: null));
        Assert.IsNull(WindowPlacement.ResolveSettingsToPersist(
            WindowState.Minimized,
            new Size(0, 0),
            new Size(0, 0),
            new PixelPoint(-32000, -32000),
            lastNormalBounds: null));
    }

    private static WindowPlacement.ScreenGeometry[] CreateScreens()
    {
        return
        [
            new(new PixelRect(0, 0, 1920, 1080), new PixelRect(0, 0, 1920, 1040), 1),
            new(new PixelRect(1920, 0, 1920, 1080), new PixelRect(1920, 0, 1920, 1040), 2),
        ];
    }
}
