namespace WhipCursor.Engine.Whips;

/// <summary>A rectangle that grows to contain what is added to it. Starts out empty.</summary>
public readonly record struct Bounds(float Left, float Top, float Right, float Bottom)
{
    public static readonly Bounds Empty =
        new(float.PositiveInfinity, float.PositiveInfinity, float.NegativeInfinity, float.NegativeInfinity);

    public bool IsEmpty => !(Left <= Right && Top <= Bottom);

    public Bounds Include(Vec2 point, float radius = 0f) => new(
        MathF.Min(Left, point.X - radius),
        MathF.Min(Top, point.Y - radius),
        MathF.Max(Right, point.X + radius),
        MathF.Max(Bottom, point.Y + radius));

    public Bounds Include(Bounds other) => new(
        MathF.Min(Left, other.Left),
        MathF.Min(Top, other.Top),
        MathF.Max(Right, other.Right),
        MathF.Max(Bottom, other.Bottom));

    public bool Contains(Vec2 point) =>
        point.X >= Left && point.X <= Right && point.Y >= Top && point.Y <= Bottom;
}
