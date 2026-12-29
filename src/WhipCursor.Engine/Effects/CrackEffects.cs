using WhipCursor.Engine.Settings;
using WhipCursor.Engine.Whips;

namespace WhipCursor.Engine.Effects;

/// <summary>One lightning bolt. Draw <see cref="CrackEffects.BoltOutline"/> times <paramref name="Size"/>.</summary>
public readonly record struct Bolt(Vec2 Center, float Angle, float Size);

/// <summary>One line of the leather burst.</summary>
public readonly record struct Streak(Vec2 From, Vec2 To, float Width);

/// <summary>
/// The short picture shown where a whip cracked: bolts for the cable, streaks for the bullwhip.
/// Positions and sizes are in pixels.
/// </summary>
public sealed class CrackEffects
{
    public const float LifeSeconds = 0.4f;

    /// <summary>Corners of a bolt of size 1.</summary>
    public static readonly IReadOnlyList<Vec2> BoltOutline =
        [new(-15f, -3f), new(3f, -10f), new(0f, -2f), new(16f, 2f), new(-4f, 11f), new(0f, 3f)];

    /// <summary>How far the light outline reaches outside a bolt of size 1.</summary>
    public const float BoltEdge = 3f;

    /// <summary>Width of a streak's dark outline, compared with the streak.</summary>
    public const float StreakEdgeWidth = 1.8f;

    private const int BoltCount = 6;
    private const int StreakCount = 14;
    private const float BoltReach = 17f; // farthest corner of BoltOutline from its centre, rounded up

    private readonly List<Crack> _cracks = [];
    private readonly List<Bolt> _bolts = [];
    private readonly List<Streak> _streaks = [];

    public IReadOnlyList<Bolt> Bolts => _bolts;
    public IReadOnlyList<Streak> Streaks => _streaks;
    public bool IsActive => _cracks.Count > 0;

    /// <summary>Contains everything to draw now, outlines included.</summary>
    public Bounds Bounds { get; private set; } = Bounds.Empty;

    /// <param name="direction">Direction the tip was moving, in radians.</param>
    /// <param name="seed">Varies the streaks. The same seed gives the same picture.</param>
    public void Add(WhipStyle style, Vec2 at, float direction, float scale, int seed)
    {
        var random = new Random(seed);
        var variation = new float[StreakCount];
        for (int i = 0; i < variation.Length; i++) variation[i] = random.NextSingle();
        _cracks.Add(new Crack(style, at, direction, scale, variation));
        Rebuild();
    }

    public void Update(float elapsedSeconds)
    {
        if (!IsActive) return;
        foreach (var crack in _cracks) crack.Age += elapsedSeconds;
        _cracks.RemoveAll(crack => crack.Age >= LifeSeconds);
        Rebuild();
    }

    public void Clear()
    {
        _cracks.Clear();
        Rebuild();
    }

    private void Rebuild()
    {
        _bolts.Clear();
        _streaks.Clear();
        Bounds = Bounds.Empty;
        foreach (var crack in _cracks)
        {
            if (crack.Style == WhipStyle.Bullwhip) AddStreaks(crack);
            else AddBolts(crack);
        }
    }

    private void AddBolts(Crack crack)
    {
        float age = crack.Age / LifeSeconds;
        float distance = (20f + 34f * MathF.Sqrt(age)) * crack.Scale;
        float size = MathF.Min(1f, (1f - age) * 1.6f) * crack.Scale;
        for (int i = 0; i < BoltCount; i++)
        {
            float angle = crack.Direction + i * MathF.Tau / BoltCount;
            var bolt = new Bolt(crack.At + Vec2.FromAngle(angle) * distance, angle, size);
            _bolts.Add(bolt);
            Bounds = Bounds.Include(bolt.Center, (BoltReach + BoltEdge) * size + 1f);
        }
    }

    private void AddStreaks(Crack crack)
    {
        const float fan = 2.6f; // radians
        float age = crack.Age / LifeSeconds;
        float left = 1f - age;
        for (int i = 0; i < StreakCount; i++)
        {
            var outward = Vec2.FromAngle(crack.Direction + (i / (StreakCount - 1f) - 0.5f) * fan);
            float distance = 14f + 38f * MathF.Sqrt(age) * (0.7f + 0.5f * crack.Variation[i]);
            var streak = new Streak(
                crack.At + outward * (distance * crack.Scale),
                crack.At + outward * ((distance + 14f * left) * crack.Scale),
                2.8f * left * crack.Scale);
            _streaks.Add(streak);
            float edge = streak.Width * StreakEdgeWidth / 2f + 1f;
            Bounds = Bounds.Include(streak.From, edge).Include(streak.To, edge);
        }
    }

    private sealed class Crack(WhipStyle style, Vec2 at, float direction, float scale, float[] variation)
    {
        public WhipStyle Style { get; } = style;
        public Vec2 At { get; } = at;
        public float Direction { get; } = direction;
        public float Scale { get; } = scale;
        public float[] Variation { get; } = variation;
        public float Age { get; set; }
    }
}
