using System.Runtime.InteropServices;


using Avalonia.Input;

namespace Tsuki.Features.Player;

[StructLayout(LayoutKind.Auto)]
internal readonly record struct ParsedShortcut(Key Key, KeyModifiers Modifiers);