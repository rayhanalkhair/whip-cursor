namespace WhipCursor.Engine.Settings;

public enum WhipStyle { MouseCable, Bullwhip }

/// <summary>Everything the user can change. Immutable: a change makes a new record.</summary>
public sealed record WhipSettings
{
    public const int MinLengthDip = 80, MaxLengthDip = 180;
    public const int MinFlickSpeedDip = 3500, MaxFlickSpeedDip = 7000;

    public bool Enabled { get; init; } = true;
    public WhipStyle Style { get; init; } = WhipStyle.MouseCable;
    public int VolumePercent { get; init; } = 50;
    public int LengthDip { get; init; } = 120;

    /// <summary>Tip speed that cracks the whip, in DIP per second.</summary>
    public int FlickSpeedDip { get; init; } = 5000;

    public bool CrackEffect { get; init; } = true;
    public bool StartWithWindows { get; init; }
    public Shortcut Shortcut { get; init; } = Shortcut.Default;

    /// <summary>The same settings with every value inside its allowed range.</summary>
    public WhipSettings Clamped() => this with
    {
        Style = Enum.IsDefined(Style) ? Style : WhipStyle.MouseCable,
        VolumePercent = Math.Clamp(VolumePercent, 0, 100),
        LengthDip = Math.Clamp(LengthDip, MinLengthDip, MaxLengthDip),
        FlickSpeedDip = Math.Clamp(FlickSpeedDip, MinFlickSpeedDip, MaxFlickSpeedDip),
        Shortcut = Shortcut.IsUsable ? Shortcut : Shortcut.Default,
    };
}
