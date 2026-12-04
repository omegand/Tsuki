using Avalonia.Input;

namespace Tsuki.Core.Input;

internal static class WindowsVirtualKeyMapper
{
    private const int VkLeft = 0x25;
    private const int VkUp = 0x26;
    private const int VkRight = 0x27;
    private const int VkDown = 0x28;
    private const int VkEscape = 0x1B;
    private const int VkTab = 0x09;
    private const int VkBack = 0x08;
    private const int VkReturn = 0x0D;
    private const int VkSpace = 0x20;
    private const int VkDelete = 0x2E;
    private const int VkInsert = 0x2D;
    private const int VkHome = 0x24;
    private const int VkEnd = 0x23;
    private const int VkPrior = 0x21;
    private const int VkNext = 0x22;
    private const int VkPause = 0x13;

    internal static Key ToAvaloniaKey(int virtualKey)
    {
        return virtualKey switch
        {
            >= 0x41 and <= 0x5A => (Key)(virtualKey - 0x41 + (int)Key.A),
            >= 0x30 and <= 0x39 => (Key)(virtualKey - 0x30 + (int)Key.D0),
            >= 0x70 and <= 0x87 => (Key)(virtualKey - 0x70 + (int)Key.F1),
            VkLeft => Key.Left,
            VkRight => Key.Right,
            VkUp => Key.Up,
            VkDown => Key.Down,
            VkEscape => Key.Escape,
            VkTab => Key.Tab,
            VkBack => Key.Back,
            VkReturn => Key.Return,
            VkSpace => Key.Space,
            VkDelete => Key.Delete,
            VkInsert => Key.Insert,
            VkHome => Key.Home,
            VkEnd => Key.End,
            VkPrior => Key.PageUp,
            VkNext => Key.PageDown,
            VkPause => Key.Pause,
            _ => Key.None,
        };
    }
}
