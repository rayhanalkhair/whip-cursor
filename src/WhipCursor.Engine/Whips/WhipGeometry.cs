using WhipCursor.Engine.Physics;
using WhipCursor.Engine.Settings;

namespace WhipCursor.Engine.Whips;

/// <summary>
/// Turns a rope pose into what a painter needs: a smooth centre line, where the grip and tip sit, and the
/// area it all covers. Positions are in pixels. Reuses its memory, so it can run every frame.
/// </summary>
public sealed class WhipGeometry
{
    private const int PointsPerSegment = 5;
    private const float EdgeSoftness = 1f; // room for anti-aliased edges, in pixels

    private readonly Vec2[] _curve;

    public WhipGeometry(WhipStyle style)
    {
        Shape = WhipShape.For(style);
        _curve = new Vec2[(Rope.PointCount - 1 - Shape.GripSegments) * PointsPerSegment + 1];
    }

    public WhipShape Shape { get; }

    /// <summary>The flexible part, from the end of the grip to the tip.</summary>
    public ReadOnlySpan<Vec2> Curve => _curve;

    public Vec2 GripStart { get; private set; }
    public float GripAngle { get; private set; }

    /// <summary>In DIP, like the sizes in <see cref="WhipShape"/>.</summary>
    public float GripLength { get; private set; }

    public Vec2 Tip { get; private set; }
    public float TipAngle { get; private set; }

    /// <summary>Contains every drawn part, outlines included.</summary>
    public Bounds Bounds { get; private set; } = Bounds.Empty;

    public void Update(ReadOnlySpan<Vec2> pose, float scale)
    {
        int grip = Shape.GripSegments;
        var gripLine = pose[grip] - pose[0];
        GripStart = pose[0];
        GripAngle = gripLine.Angle;
        GripLength = gripLine.Length / scale;

        BuildCurve(pose, grip);

        Tip = _curve[^1];
        int last = _curve.Length - 1 - Shape.TipAngleInset;
        TipAngle = (_curve[Math.Min(last + 1, _curve.Length - 1)] - _curve[last - 1]).Angle;

        Bounds = Measure(scale);
    }

    private void BuildCurve(ReadOnlySpan<Vec2> pose, int from)
    {
        int next = 0;
        for (int i = from; i < pose.Length - 1; i++)
        {
            var before = pose[i - 1];
            var after = pose[Math.Min(i + 2, pose.Length - 1)];
            for (int k = 0; k < PointsPerSegment; k++)
                _curve[next++] = CatmullRom(before, pose[i], pose[i + 1], after, (float)k / PointsPerSegment);
        }
        _curve[next] = pose[^1];
    }

    private Bounds Measure(float scale)
    {
        var bounds = Bounds.Empty;
        for (int i = 0; i < _curve.Length; i++)
        {
            float halfWidth = Shape.BodyWidth((float)i / (_curve.Length - 1)) / 2f + Shape.LightEdge;
            bounds = bounds.Include(_curve[i], halfWidth * scale + EdgeSoftness);
        }

        bounds = IncludeBox(bounds, Shape.GripBox(GripLength), GripStart, GripAngle, scale);
        foreach (var box in Shape.TipBoxes) bounds = IncludeBox(bounds, box, Tip, TipAngle, scale);
        foreach (float spread in Shape.FringeAngles)
        {
            var end = Tip + Vec2.FromAngle(TipAngle + spread) * (Shape.FringeLength * scale);
            bounds = bounds.Include(end, scale + EdgeSoftness);
        }
        return bounds;
    }

    private Bounds IncludeBox(Bounds bounds, Box box, Vec2 at, float angle, float scale)
    {
        var grown = box.Grow(Shape.LightEdge);
        var along = Vec2.FromAngle(angle) * scale;
        var across = new Vec2(-along.Y, along.X);
        var corner = at + along * grown.Left + across * grown.Top;
        var width = along * grown.Width;
        var height = across * grown.Height;
        return bounds
            .Include(corner, EdgeSoftness)
            .Include(corner + width, EdgeSoftness)
            .Include(corner + height, EdgeSoftness)
            .Include(corner + width + height, EdgeSoftness);
    }

    private static Vec2 CatmullRom(Vec2 a, Vec2 b, Vec2 c, Vec2 d, float t) =>
        (b * 2f
         + (c - a) * t
         + (a * 2f - b * 5f + c * 4f - d) * (t * t)
         + (b * 3f - a - c * 3f + d) * (t * t * t)) * 0.5f;
}
