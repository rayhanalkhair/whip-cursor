using System.Numerics;

namespace WhipCursor.Engine.Settings;

/// <summary>Values match the Windows MOD_* flags.</summary>
[Flags]
public enum ShortcutModifiers { None = 0, Alt = 1, Ctrl = 2, Shift = 4 }

/// <summary>A key combination. <paramref name="Key"/> is a Windows virtual-key code.</summary>
public sealed record Shortcut(ShortcutModifiers Modifiers, int Key)
{
    private const ShortcutModifiers AllModifiers = ShortcutModifiers.Alt | ShortcutModifiers.Ctrl | ShortcutModifiers.Shift;

    public static readonly Shortcut Default = new(ShortcutModifiers.Ctrl | ShortcutModifiers.Alt, 'W');

    /// <summary>Two modifiers are required, so common shortcuts such as Ctrl + C can never be taken over.</summary>
    public bool IsUsable =>
        (Modifiers & ~AllModifiers) == 0
        && BitOperations.PopCount((uint)Modifiers) >= 2
        && Key is > 0 and < 255
        && !IsModifierKey(Key);

    // Shift, Ctrl, Alt; the Windows keys; and the left/right variants.
    private static bool IsModifierKey(int key) => key is (>= 0x10 and <= 0x12) or 0x5B or 0x5C or (>= 0xA0 and <= 0xA5);
}
