namespace WhipCursor.Engine.Tests.Paths;

/// <summary>A made-up mouse movement: a position for every moment. Nothing here was recorded from a real mouse.</summary>
public sealed record MousePath(string Name, double Seconds, Func<double, Vec2> At)
{
    public static readonly Vec2 Start = new(600, 500);

    /// <summary>Small circles, as when pointing at things close together.</summary>
    public static MousePath SlowPointing { get; } = new("slow pointing", 3, t =>
        Start + new Vec2(60f * MathF.Sin((float)t * 4f), 60f * (1f - MathF.Cos((float)t * 4f))));

    public static readonly Vec2[] Directions =
        [new(1, 0), new(-1, 0), new(0, -1), new(0, 1), new(0.7071f, 0.7071f), new(0.7071f, -0.7071f)];

    /// <summary>One smooth move across most of the screen, slow at both ends like a hand movement.</summary>
    public static MousePath Reach(float distance = 900f, double seconds = 0.6, Vec2? direction = null) =>
        new($"reach {distance} in {seconds}s", seconds, t => Start + (direction ?? new Vec2(1, 0)) * (distance * Smooth(t / seconds)));

    /// <summary>A sharp flick, ending where the hand stops.</summary>
    public static MousePath Flick(float distance = 350f, double seconds = 0.06, Vec2? direction = null) =>
        new($"flick {distance} in {seconds}s", seconds, t => Start + (direction ?? new Vec2(1, 0)) * (distance * Smooth(t / seconds)));

    /// <summary>Straight moves that turn every fifteenth of a second, some of them fast enough to crack.</summary>
    public static MousePath Zigzag { get; } = new("zigzag", 1, t =>
    {
        ReadOnlySpan<float> x = [0, 40, 120, 90, 500, 500, 500, 430, 300, 310, 320, 700, 690, 690, 600, 600];
        int i = Math.Clamp((int)(t * 15 + 1e-9), 0, 14);
        return Start + new Vec2(x[i] + (x[i + 1] - x[i]) * (float)(t * 15 - i), 0f);
    });

    /// <summary>The pointer is moved by a program or wraps to another monitor: no time passes in between.</summary>
    public static MousePath Jump(Vec2 by) => new($"jump {by.X},{by.Y}", 0.5, t => t < 0.25 ? Start : Start + by);

    // Minimum-jerk curve, the usual model for a hand movement.
    private static float Smooth(double u)
    {
        float x = (float)Math.Clamp(u, 0, 1);
        return x * x * x * (10f - 15f * x + 6f * x * x);
    }
}
