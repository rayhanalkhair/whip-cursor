using WhipCursor.Engine.Settings;

namespace WhipCursor.Engine.Whips;

/// <summary>
/// A rounded rectangle in DIP, in the space of the part it belongs to: X runs along the whip, Y across it.
/// </summary>
public readonly record struct Box(float Left, float Top, float Width, float Height, float Radius)
{
    public Box Grow(float by) => new(Left - by, Top - by, Width + by * 2f, Height + by * 2f, Radius);
}

/// <summary>The measurements of one whip style, in DIP. They come from the approved mockup.</summary>
public sealed class WhipShape
{
    private readonly Func<float, float> _bodyWidth;
    private readonly Func<float, Box> _gripBox;

    private WhipShape(Func<float, float> bodyWidth, Func<float, Box> gripBox)
    {
        _bodyWidth = bodyWidth;
        _gripBox = gripBox;
    }

    /// <summary>Beige cable: a strain relief at the pointer and a USB plug at the tip.</summary>
    public static WhipShape MouseCable { get; } = new(_ => 4.6f, _ => new Box(-2f, -5f, 20f, 10f, 3.5f))
    {
        GripSegments = 2,
        DarkEdge = 1.5f,
        LightEdge = 2.6f,
        TipBoxes = [new Box(-4f, -8f, 22f, 16f, 3f), new Box(17f, -6f, 15f, 12f, 1.5f)],
        // The plug follows the cable a little before its end, so it does not twitch with the last point.
        TipAngleInset = 2,
    };

    /// <summary>Leather whip: a stiff handle, a tapering braid and a frayed end.</summary>
    public static WhipShape Bullwhip { get; } =
        new(u => 8f * MathF.Pow(1f - u, 0.7f) + 1f, gripLength => new Box(-6f, -6.5f, gripLength + 9f, 13f, 4f))
        {
            GripSegments = 4,
            DarkEdge = 0.8f,
            LightEdge = 1.8f,
            FringeAngles = [-0.3f, 0f, 0.3f],
            FringeLength = 10f,
        };

    public static WhipShape For(WhipStyle style) => style == WhipStyle.Bullwhip ? Bullwhip : MouseCable;

    /// <summary>Rope segments that form the stiff part at the pointer.</summary>
    public int GripSegments { get; private init; }

    /// <summary>How far the dark outline reaches outside the whip.</summary>
    public float DarkEdge { get; private init; }

    /// <summary>How far the light outline, drawn first, reaches outside the whip.</summary>
    public float LightEdge { get; private init; }

    /// <summary>Solid parts at the tip, such as a plug.</summary>
    public IReadOnlyList<Box> TipBoxes { get; private init; } = [];

    /// <summary>Loose strands at the tip, as angles from the tip's direction.</summary>
    public IReadOnlyList<float> FringeAngles { get; private init; } = [];

    public float FringeLength { get; private init; }

    internal int TipAngleInset { get; private init; }

    /// <summary>Width at <paramref name="along"/>: 0 at the grip, 1 at the tip.</summary>
    public float BodyWidth(float along) => _bodyWidth(Math.Clamp(along, 0f, 1f));

    /// <summary>The handle or strain relief, for a grip of this length.</summary>
    public Box GripBox(float gripLength) => _gripBox(gripLength);
}
