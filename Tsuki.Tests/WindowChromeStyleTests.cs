using System.Reflection;
using System.Xml.Linq;

using Avalonia.Controls.Chrome;
using Avalonia.Controls.Metadata;

namespace Tsuki.Tests;

[TestClass]
public sealed class WindowChromeStyleTests
{
    private const string MaximizeIconKey = "IconWindowMaximize";
    private const string RestoreIconKey = "IconWindowRestore";
    private const string MaximizeButtonSelector =
        "WindowDrawnDecorations:normal /template/ PathIcon#RestoreButtonPath";
    private const string RestoreButtonSelector =
        "WindowDrawnDecorations:maximized /template/ PathIcon#RestoreButtonPath";

    private static readonly XNamespace Avalonia = "https://github.com/avaloniaui";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    [TestMethod]
    public void Icons_DefineDistinctMaximizeAndRestoreGeometries()
    {
        var icons = Load("Icons.axaml");

        var maximize = FindGeometry(icons, MaximizeIconKey);
        var restore = FindGeometry(icons, RestoreIconKey);

        Assert.IsFalse(string.IsNullOrWhiteSpace(maximize));
        Assert.IsFalse(string.IsNullOrWhiteSpace(restore));
        Assert.AreNotEqual(maximize, restore, StringComparer.Ordinal);
    }

    [TestMethod]
    public void WindowChrome_SwitchesRestoreButtonDataWithWindowState()
    {
        var styles = Load("WindowChrome.axaml");

        AssertDataSetter(styles, MaximizeButtonSelector, MaximizeIconKey);
        AssertDataSetter(styles, RestoreButtonSelector, RestoreIconKey);
    }

    [TestMethod]
    public void WindowDrawnDecorations_ExposesThePseudoClassesAndPartsUsedByWindowChrome()
    {
        var pseudoClasses = typeof(WindowDrawnDecorations)
            .GetCustomAttributes<PseudoClassesAttribute>(inherit: false)
            .SelectMany(attribute => attribute.PseudoClasses)
            .ToArray();
        var templateParts = typeof(WindowDrawnDecorations)
            .GetCustomAttributes<TemplatePartAttribute>(inherit: false)
            .Select(attribute => attribute.Name)
            .ToArray();

        CollectionAssert.Contains(pseudoClasses, ":normal");
        CollectionAssert.Contains(pseudoClasses, ":maximized");
        CollectionAssert.Contains(templateParts, "PART_MaximizeButton");
    }

    private static void AssertDataSetter(XDocument styles, string selector, string resourceKey)
    {
        var style = styles.Root?
            .Elements(Avalonia + "Style")
            .SingleOrDefault(element => string.Equals(
                (string?)element.Attribute("Selector"),
                selector,
                StringComparison.Ordinal));

        Assert.IsNotNull(style, $"Missing style for selector '{selector}'.");
        var setter = style.Elements(Avalonia + "Setter")
            .SingleOrDefault(element => string.Equals(
                (string?)element.Attribute("Property"),
                "Data",
                StringComparison.Ordinal));

        Assert.IsNotNull(setter, $"Style '{selector}' does not set Data.");
        Assert.AreEqual(
            $"{{DynamicResource {resourceKey}}}",
            (string?)setter.Attribute("Value"),
            StringComparer.Ordinal);
    }

    private static string FindGeometry(XDocument document, string key)
    {
        var geometry = document.Root?
            .Elements(Avalonia + "StreamGeometry")
            .SingleOrDefault(element => string.Equals(
                (string?)element.Attribute(Xaml + "Key"),
                key,
                StringComparison.Ordinal));

        Assert.IsNotNull(geometry, $"Missing StreamGeometry '{key}'.");
        return geometry.Value;
    }

    private static XDocument Load(string fileName)
    {
        var resourceName = $"Tsuki.Tests.Theme.{fileName}";
        using var stream = typeof(WindowChromeStyleTests).Assembly
            .GetManifestResourceStream(resourceName);

        Assert.IsNotNull(stream, $"Missing embedded resource '{resourceName}'.");
        return XDocument.Load(stream);
    }
}
