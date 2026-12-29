namespace WhipCursor.Engine.Physics;

/// <summary>
/// A chain of points hanging from an anchor, moved in fixed time steps (Verlet integration).
/// The first <see cref="GripSegments"/> segments form a stiff handle. A last pass from the anchor to the tip
/// makes sure no segment is ever too long, which keeps the rope stable however the anchor moves.
/// </summary>
public sealed class Rope
{
    public const int PointCount = 24;
    public const int StepsPerSecond = 240;
    public const float StepSeconds = 1f / StepsPerSecond;

    private const int SolverPasses = 16;

    // v0.1.0 kept 0.9 of the speed per step at 120 steps a second. The square root gives the same at 240.
    private static readonly float SpeedKept = MathF.Sqrt(0.9f);

    private readonly Vec2[] _points = new Vec2[PointCount];
    private readonly Vec2[] _previous = new Vec2[PointCount];

    public Rope(Vec2 anchor, float length, int gripSegments)
    {
        SetLength(length);
        GripSegments = gripSegments;
        Reset(anchor);
    }

    public ReadOnlySpan<Vec2> Points => _points;
    public Vec2 Tip => _points[^1];
    public float SegmentLength { get; private set; }

    /// <summary>Downward pull in pixels per second squared.</summary>
    public float Gravity { get; set; } = 900f;

    public int GripSegments
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, PointCount - 2);
            field = value;
        }
    }

    /// <summary>Tip movement during the last step, in pixels per second.</summary>
    public Vec2 TipVelocity => (_points[^1] - _previous[^1]) * StepsPerSecond;

    /// <summary>Speed of the fastest hanging point during the last step, in pixels per second.</summary>
    public float MaxSpeed { get; private set; }

    /// <summary>Resizes the current pose around the anchor, so the rope neither kicks nor folds.</summary>
    public void SetLength(float length)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);
        float newSegment = length / (PointCount - 1);
        if (SegmentLength > 0f)
        {
            float ratio = newSegment / SegmentLength;
            for (int i = 1; i < PointCount; i++)
            {
                _points[i] = _points[0] + (_points[i] - _points[0]) * ratio;
                _previous[i] = _previous[0] + (_previous[i] - _previous[0]) * ratio;
            }
        }
        SegmentLength = newSegment;
    }

    /// <summary>Hangs straight down from the anchor, at rest.</summary>
    public void Reset(Vec2 anchor)
    {
        for (int i = 0; i < PointCount; i++) _points[i] = anchor + new Vec2(0f, i * SegmentLength);
        _points.CopyTo(_previous, 0);
        MaxSpeed = 0f;
    }

    public void Step(Vec2 anchor)
    {
        // The tiny sideways pull, left and right in turn, lets a rope folded exactly in line swing out.
        float down = Gravity * StepSeconds * StepSeconds, sideways = down * 0.002f;
        _previous[0] = _points[0];
        _points[0] = anchor;
        for (int i = 1; i < PointCount; i++)
        {
            var current = _points[i];
            _points[i] = current + (current - _previous[i]) * SpeedKept + new Vec2(i % 2 == 0 ? sideways : -sideways, down);
            _previous[i] = current;
        }

        for (int pass = 0; pass < SolverPasses; pass++)
            for (int i = 1; i < PointCount; i++)
                PullTogether(i);

        StraightenGrip();
        for (int i = GripSegments + 1; i < PointCount; i++) ShortenToFit(i);

        float fastest = 0f;
        for (int i = 1; i < PointCount; i++) fastest = MathF.Max(fastest, (_points[i] - _previous[i]).Length);
        MaxSpeed = fastest * StepsPerSecond;
    }

    /// <summary>The pose between the last two steps: 0 is the earlier one, 1 the latest.</summary>
    public void Interpolate(float fraction, Span<Vec2> pose)
    {
        for (int i = 0; i < PointCount; i++) pose[i] = Vec2.Lerp(_previous[i], _points[i], fraction);
    }

    private void PullTogether(int i)
    {
        var delta = _points[i] - _points[i - 1];
        float length = delta.Length;
        if (length < 1e-4f) return;

        var correction = delta * ((length - SegmentLength) / length);
        if (i == 1)
        {
            _points[1] -= correction; // the anchor does not move
            return;
        }
        _points[i - 1] += correction * 0.5f;
        _points[i] -= correction * 0.5f;
    }

    private void StraightenGrip()
    {
        var end = _points[GripSegments] - _points[0];
        float length = end.Length;
        var direction = length < 1e-4f ? new Vec2(0f, 1f) : end * (1f / length);
        for (int i = 1; i <= GripSegments; i++) _points[i] = _points[0] + direction * (i * SegmentLength);
    }

    private void ShortenToFit(int i)
    {
        var delta = _points[i] - _points[i - 1];
        float length = delta.Length;
        if (length > SegmentLength) _points[i] = _points[i - 1] + delta * (SegmentLength / length);
    }
}
