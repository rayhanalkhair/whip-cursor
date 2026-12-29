using WhipCursor.Engine.Physics;

namespace WhipCursor.Engine.Tests.Physics;

public class RopeTests
{
    private const float Length = 120f;
    private static readonly Vec2 Start = new(500, 500);

    private static Rope NewRope(int gripSegments = 2) => new(Start, Length, gripSegments);

    private static void StepMany(Rope rope, Vec2 anchor, int steps)
    {
        for (int i = 0; i < steps; i++) rope.Step(anchor);
    }

    [Fact]
    public void NewRope_HangsStraightDown()
    {
        var rope = NewRope();

        Assert.Equal(Start, rope.Points[0]);
        Assert.Equal(Start.X, rope.Tip.X);
        Assert.Equal(Start.Y + Length, rope.Tip.Y, 0.01);
    }

    [Fact]
    public void WildMovement_NeverStretchesTheRope()
    {
        var rope = NewRope();
        var random = new Random(1);
        for (int step = 0; step < 2000; step++)
        {
            rope.Step(new Vec2(random.Next(0, 2000), random.Next(0, 1200)));

            float total = 0f;
            for (int i = 1; i < rope.Points.Length; i++)
            {
                Assert.True(rope.Points[i].IsFinite);
                total += (rope.Points[i] - rope.Points[i - 1]).Length;
            }
            Assert.True(total <= Length * 1.001f, $"step {step}: {total}");
        }
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void Grip_StaysStraight(int gripSegments)
    {
        var rope = NewRope(gripSegments);
        for (int step = 0; step < 500; step++)
        {
            rope.Step(Start + new Vec2(150f * MathF.Sin(step * 0.1f), 40f * MathF.Cos(step * 0.07f)));

            var end = rope.Points[gripSegments] - rope.Points[0];
            Assert.Equal(rope.SegmentLength * gripSegments, end.Length, 0.01);
            for (int i = 1; i < gripSegments; i++)
                Assert.True((rope.Points[i] - (rope.Points[0] + end * ((float)i / gripSegments))).Length < 0.01f);
        }
    }

    [Fact]
    public void AfterMovement_SettlesBelowTheAnchor()
    {
        var rope = NewRope();
        for (int step = 0; step < 100; step++) rope.Step(Start + new Vec2(step * 4f, 0f));

        StepMany(rope, new Vec2(900, 500), Rope.StepsPerSecond * 3);

        Assert.True(rope.MaxSpeed < 5f, $"{rope.MaxSpeed}");
        Assert.Equal(900f, rope.Tip.X, 1.0);
        Assert.Equal(500f + Length, rope.Tip.Y, 1.0);
    }

    [Fact]
    public void NewLength_IsReached()
    {
        var rope = NewRope();
        rope.SetLength(180f);
        StepMany(rope, Start, Rope.StepsPerSecond * 2);

        Assert.Equal(500f + 180f, rope.Tip.Y, 1.0);
    }

    [Theory]
    [InlineData(200)]
    [InlineData(-200)]
    [InlineData(60)]
    public void StraightUpOrDownMovement_DoesNotLeaveTheRopeFolded(int distance)
    {
        var rope = NewRope();
        for (int step = 1; step <= 10; step++) rope.Step(Start + new Vec2(0f, distance * step / 10f));

        StepMany(rope, Start + new Vec2(0f, distance), Rope.StepsPerSecond * 4);

        Assert.Equal(Start.Y + distance + Length, rope.Tip.Y, 1.0);
    }

    [Fact]
    public void NewLength_AppliesAtOnceWithoutAKick()
    {
        var rope = NewRope();
        rope.SetLength(80f);

        Assert.Equal(580f, rope.Tip.Y, 0.01);
        Assert.Equal(0f, rope.TipVelocity.Length, 0.01);
    }

    [Fact]
    public void Interpolation_RunsFromThePreviousStepToTheLatest()
    {
        var rope = NewRope();
        rope.Step(Start);
        var before = rope.Points.ToArray();
        rope.Step(Start + new Vec2(10, 0));
        var pose = new Vec2[Rope.PointCount];

        rope.Interpolate(0f, pose);
        Assert.Equal(before, pose);
        rope.Interpolate(1f, pose);
        Assert.Equal(rope.Points.ToArray(), pose);
        rope.Interpolate(0.5f, pose);
        Assert.Equal(505f, pose[0].X, 0.001);
    }
}
