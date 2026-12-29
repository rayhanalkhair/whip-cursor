using WhipCursor.Engine.Physics;
using WhipCursor.Engine.Tests.Paths;

namespace WhipCursor.Engine.Tests.Physics;

public class WhipSimulatorTests
{
    private static readonly int[] FrameRates = [60, 144, 165];

    private static WhipSimulator NewSimulator(float length = 120f, float flick = 5000f, int grip = 2, float scale = 1f) =>
        new(MousePath.Start, new WhipBehaviour(length, flick, grip, scale));

    /// <summary>Plays the path, then holds still for a second. Returns the number of cracks.</summary>
    private static int Play(WhipSimulator simulator, MousePath path, int framesPerSecond, Action<int>? afterFrame = null)
    {
        int cracks = 0;
        int frames = (int)((path.Seconds + 1) * framesPerSecond);
        for (int i = 1; i <= frames; i++)
        {
            var mouse = path.At(Math.Min(path.Seconds, (double)i / framesPerSecond));
            cracks += simulator.Advance(mouse, 1.0 / framesPerSecond).Cracks;
            afterFrame?.Invoke(i);
        }
        return cracks;
    }

    public static TheoryData<float, float, int> EveryLengthFlickAndGrip()
    {
        var data = new TheoryData<float, float, int>();
        foreach (float length in new[] { 80f, 120f, 180f })
            foreach (float flick in new[] { 3500f, 5000f, 7000f })
                foreach (int grip in new[] { 2, 4 })
                    data.Add(length, flick, grip);
        return data;
    }

    [Theory]
    [MemberData(nameof(EveryLengthFlickAndGrip))]
    public void Flick_CracksExactlyOnce(float length, float flick, int grip)
    {
        foreach (int rate in FrameRates)
            foreach (var direction in MousePath.Directions)
            {
                int cracks = Play(NewSimulator(length, flick, grip), MousePath.Flick(direction: direction), rate);
                Assert.True(cracks == 1, $"{cracks} cracks towards {direction} at {rate} fps");
            }
    }

    [Theory]
    [MemberData(nameof(EveryLengthFlickAndGrip))]
    public void Pointing_NeverCracks(float length, float flick, int grip)
    {
        foreach (int rate in FrameRates)
        {
            Assert.Equal(0, Play(NewSimulator(length, flick, grip), MousePath.SlowPointing, rate));
            foreach (var direction in MousePath.Directions)
            {
                int cracks = Play(NewSimulator(length, flick, grip), MousePath.Reach(900f, 0.8, direction), rate);
                Assert.True(cracks == 0, $"{cracks} cracks towards {direction} at {rate} fps");
            }
        }
    }

    [Fact]
    public void QuickReach_DoesNotCrackOnMediumOrHard()
    {
        foreach (float length in new[] { 80f, 120f, 180f })
            foreach (float flick in new[] { 5000f, 7000f })
                foreach (var direction in MousePath.Directions)
                    Assert.Equal(0, Play(NewSimulator(length, flick), MousePath.Reach(900f, 0.6, direction), 60));
    }

    [Fact]
    public void GentleFlick_CracksOnGentleButNotOnHard()
    {
        var path = MousePath.Flick(200f, 0.12);

        Assert.Equal(1, Play(NewSimulator(flick: 3500f), path, 60));
        Assert.Equal(0, Play(NewSimulator(flick: 7000f), path, 60));
    }

    [Theory]
    [InlineData(1920, 0)]
    [InlineData(400, 0)]
    [InlineData(0, -600)]
    [InlineData(-2500, 900)]
    public void PointerJump_NeverCracks(float x, float y)
    {
        foreach (int rate in FrameRates)
            Assert.Equal(0, Play(NewSimulator(flick: 3500f), MousePath.Jump(new Vec2(x, y)), rate));
    }

    [Fact]
    public void Scale_DoesNotChangeWhatCracks()
    {
        foreach (float scale in new[] { 1f, 1.5f, 2f })
        {
            var simulator = NewSimulator(scale: scale);
            int cracks = 0;
            var path = MousePath.Flick();
            for (int i = 1; i <= 90; i++)
            {
                var mouse = path.At(Math.Min(path.Seconds, i / 60.0));
                cracks += simulator.Advance(MousePath.Start + (mouse - MousePath.Start) * scale, 1.0 / 60).Cracks;
            }
            Assert.Equal(1, cracks);
        }
    }

    [Fact]
    public void Crack_ReportsWhereAndWhichWay()
    {
        var simulator = NewSimulator();
        var path = MousePath.Flick();
        for (int i = 1; i <= 60; i++)
        {
            var frame = simulator.Advance(path.At(Math.Min(path.Seconds, i / 60.0)), 1.0 / 60);
            if (frame.Cracks == 0) continue;

            Assert.InRange(frame.CrackPosition.X, 450f, 1100f);
            Assert.InRange(frame.CrackDirection, -MathF.PI, MathF.PI);
            Assert.True(MathF.Cos(frame.CrackDirection) > 0f, "a flick to the right cracks to the right");
            return;
        }
        Assert.Fail("no crack");
    }

    [Fact]
    public void SamePathAt60And165Frames_GivesTheSameWhip()
    {
        // The path turns only at moments both rates see, every fifteenth of a second. On a curved path the two
        // rates get different mouse positions, and no simulation can recover what 60 frames a second missed.
        var path = MousePath.Zigzag;
        var slow = NewSimulator();
        var fast = NewSimulator();
        var slowTips = new List<Vec2>();
        var fastTips = new List<Vec2>();
        var pose = new Vec2[Rope.PointCount];

        int slowCracks = Play(slow, path, 60, i => { if (i % 4 == 0) { slow.GetPose(pose); slowTips.Add(pose[^1]); } });
        int fastCracks = Play(fast, path, 165, i => { if (i % 11 == 0) { fast.GetPose(pose); fastTips.Add(pose[^1]); } });

        Assert.True(slowCracks > 0);
        Assert.Equal(slowCracks, fastCracks);
        Assert.True(slowTips.Count >= 25);
        for (int i = 0; i < slowTips.Count; i++)
        {
            float apart = (slowTips[i] - fastTips[i]).Length;
            Assert.True(apart <= 120f * 0.05f, $"{(i + 1) / 15.0:0.00}s: {apart:0.0} px apart");
        }
    }

    [Fact]
    public void CurvedReach_StaysWithinTenPercent_At60And165Frames()
    {
        // Looser than the test above: at 60 frames a second the curve arrives as fewer, longer straight pieces.
        var path = MousePath.Reach(900f, 0.8);
        var slow = NewSimulator();
        var fast = NewSimulator();
        var slowTips = new List<Vec2>();
        var fastTips = new List<Vec2>();
        var pose = new Vec2[Rope.PointCount];
        Play(slow, path, 60, i => { if (i % 4 == 0) { slow.GetPose(pose); slowTips.Add(pose[^1]); } });
        Play(fast, path, 165, i => { if (i % 11 == 0) { fast.GetPose(pose); fastTips.Add(pose[^1]); } });

        Assert.All(slowTips.Zip(fastTips), pair => Assert.True((pair.First - pair.Second).Length <= 12f));
    }

    [Fact]
    public void ExtremeFlick_NeverCracksTwice()
    {
        foreach (float distance in new[] { 600f, 750f, 780f, 1000f })
            foreach (int rate in FrameRates)
                Assert.InRange(Play(NewSimulator(flick: 3500f), MousePath.Flick(distance, 0.05), rate), 0, 1);
    }

    [Fact]
    public void PointerJump_AsksForOneMoreDrawing()
    {
        var simulator = NewSimulator();
        var far = MousePath.Start + new Vec2(1920, 0);

        Assert.False(simulator.Advance(far, 1.0 / 60).IsSettled);
        Assert.Equal(far + new Vec2(0, 120), simulator.Rope.Tip);
    }

    [Theory]
    [InlineData(0.2)]
    [InlineData(1)]
    [InlineData(3600)]
    public void PointerMovedDuringAPause_DoesNotCrack(double pause)
    {
        foreach (float distance in new[] { 100f, 300f, 500f })
        {
            var simulator = NewSimulator(flick: 3500f);
            var end = MousePath.Start + new Vec2(distance, 0);
            int cracks = simulator.Advance(end, pause).Cracks;
            for (int i = 0; i < 120; i++) cracks += simulator.Advance(end, 1.0 / 60).Cracks;

            Assert.Equal(0, cracks);
        }
    }

    [Fact]
    public void AfterMovement_ReportsSettled_AndNotBefore()
    {
        var simulator = NewSimulator();
        for (int i = 1; i <= 20; i++)
            Assert.False(simulator.Advance(MousePath.Start + new Vec2(10f * i, 0f), 1.0 / 60).IsSettled);

        var end = MousePath.Start + new Vec2(200f, 0f);
        WhipFrame last = default;
        for (int i = 0; i < 300; i++) last = simulator.Advance(end, 1.0 / 60);

        Assert.True(last.IsSettled);
        Assert.False(simulator.Advance(end + new Vec2(1f, 0f), 0.0001).IsSettled);
    }

    [Fact]
    public void WakingFromSleep_DoesNotCrackOrBreak()
    {
        var simulator = NewSimulator();

        Assert.Equal(0, simulator.Advance(MousePath.Start, 3600).Cracks);
        foreach (var point in simulator.Rope.Points) Assert.True(point.IsFinite);
    }

    [Fact]
    public void Pose_HangsExactlyFromThePointer_AndKeepsItsLength()
    {
        var simulator = NewSimulator();
        var path = MousePath.Flick();
        var pose = new Vec2[Rope.PointCount];
        for (int i = 1; i <= 60; i++)
        {
            var mouse = path.At(Math.Min(path.Seconds, i / 165.0));
            simulator.Advance(mouse, 1.0 / 165);
            simulator.GetPose(pose);

            Assert.Equal(mouse, pose[0]);
            float total = 0f;
            for (int p = 1; p < pose.Length; p++) total += (pose[p] - pose[p - 1]).Length;
            Assert.True(total <= 120f * 1.001f);
        }
    }

    [Fact]
    public void ChangingSettings_DoesNotCrackOrMoveThePointerEnd()
    {
        var simulator = NewSimulator();
        simulator.Configure(new WhipBehaviour(180f, 3500f, 4, 1.5f));

        Assert.Equal(MousePath.Start, simulator.Rope.Points[0]);
        Assert.Equal(0, simulator.Advance(MousePath.Start, 1.0 / 60).Cracks);
        Assert.Equal(MousePath.Start.Y + 270f, simulator.Rope.Tip.Y, 2.0);
    }
}
