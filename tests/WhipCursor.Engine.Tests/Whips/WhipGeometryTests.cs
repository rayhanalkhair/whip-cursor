using WhipCursor.Engine.Physics;
using WhipCursor.Engine.Settings;
using WhipCursor.Engine.Whips;

namespace WhipCursor.Engine.Tests.Whips;

public class WhipGeometryTests
{
    private static Vec2[] StraightDown(float segment = 5f)
    {
        var pose = new Vec2[Rope.PointCount];
        for (int i = 0; i < pose.Length; i++) pose[i] = new Vec2(300, 200 + i * segment);
        return pose;
    }

    private static Vec2[] RandomPose(Random random, int gripSegments, float segment)
    {
        var pose = new Vec2[Rope.PointCount];
        pose[0] = new Vec2(random.Next(-2000, 2000), random.Next(-2000, 2000));
        float angle = random.NextSingle() * MathF.Tau;
        for (int i = 1; i < pose.Length; i++)
        {
            if (i > gripSegments) angle += (random.NextSingle() - 0.5f) * 3f;
            pose[i] = pose[i - 1] + Vec2.FromAngle(angle) * segment;
        }
        return pose;
    }

    private static IEnumerable<Vec2> Corners(Box box, float grow, Vec2 at, float angle, float scale)
    {
        var grown = box.Grow(grow);
        var along = Vec2.FromAngle(angle);
        var across = new Vec2(-along.Y, along.X);
        foreach (float x in new[] { grown.Left, grown.Left + grown.Width })
            foreach (float y in new[] { grown.Top, grown.Top + grown.Height })
                yield return at + (along * x + across * y) * scale;
    }

    [Theory]
    [InlineData(WhipStyle.MouseCable)]
    [InlineData(WhipStyle.Bullwhip)]
    public void Bounds_ContainEveryShapePoint_ForRandomPoses(WhipStyle style)
    {
        var random = new Random(7);
        var geometry = new WhipGeometry(style);
        var shape = geometry.Shape;
        for (int run = 0; run < 1000; run++)
        {
            float scale = new[] { 1f, 1.25f, 1.5f, 2f }[run % 4];
            float length = new[] { 80f, 120f, 180f }[run % 3];
            var pose = RandomPose(random, shape.GripSegments, length * scale / (Rope.PointCount - 1));
            geometry.Update(pose, scale);

            var points = new List<Vec2>();
            var curve = geometry.Curve.ToArray();
            for (int i = 0; i < curve.Length; i++)
            {
                float radius = (shape.BodyWidth(i / (curve.Length - 1f)) / 2f + shape.LightEdge) * scale;
                for (int k = 0; k < 8; k++) points.Add(curve[i] + Vec2.FromAngle(k * MathF.PI / 4f) * radius);
            }
            points.AddRange(Corners(shape.GripBox(geometry.GripLength), shape.LightEdge, geometry.GripStart, geometry.GripAngle, scale));
            foreach (var box in shape.TipBoxes)
                points.AddRange(Corners(box, shape.LightEdge, geometry.Tip, geometry.TipAngle, scale));
            foreach (float spread in shape.FringeAngles)
                points.Add(geometry.Tip + Vec2.FromAngle(geometry.TipAngle + spread) * (shape.FringeLength * scale));

            var bounds = geometry.Bounds;
            Assert.All(points, p => Assert.True(bounds.Contains(p), $"run {run}: {p} is outside {bounds}"));

            float slack = 2f * scale + 2f;
            Assert.True(points.Min(p => p.X) - bounds.Left <= slack && bounds.Right - points.Max(p => p.X) <= slack, "too wide");
            Assert.True(points.Min(p => p.Y) - bounds.Top <= slack && bounds.Bottom - points.Max(p => p.Y) <= slack, "too tall");
        }
    }

    [Theory]
    [InlineData(WhipStyle.MouseCable, 2)]
    [InlineData(WhipStyle.Bullwhip, 4)]
    public void HangingWhip_RunsFromGripToTip(WhipStyle style, int gripSegments)
    {
        var geometry = new WhipGeometry(style);
        geometry.Update(StraightDown(), 1f);

        Assert.Equal(gripSegments, geometry.Shape.GripSegments);
        Assert.Equal(new Vec2(300, 200), geometry.GripStart);
        Assert.Equal(gripSegments * 5f, geometry.GripLength, 0.001);
        Assert.Equal(MathF.PI / 2f, geometry.GripAngle, 0.001);
        Assert.Equal(MathF.PI / 2f, geometry.TipAngle, 0.001);
        Assert.Equal(200f + gripSegments * 5f, geometry.Curve[0].Y, 0.001);
        Assert.Equal(new Vec2(300, 200 + 23 * 5), geometry.Tip);
        Assert.Equal(geometry.Tip, geometry.Curve[^1]);
    }

    [Fact]
    public void Curve_PassesThroughEveryRopePoint()
    {
        var geometry = new WhipGeometry(WhipStyle.MouseCable);
        var pose = RandomPose(new Random(3), 2, 5f);
        geometry.Update(pose, 1f);
        var curve = geometry.Curve.ToArray();

        for (int i = 2; i < pose.Length; i++)
            Assert.True(curve.Min(c => (c - pose[i]).Length) < 0.01f);
    }

    [Fact]
    public void GripLength_IsInDip_AtEveryScale()
    {
        var geometry = new WhipGeometry(WhipStyle.Bullwhip);
        geometry.Update(StraightDown(10f), 2f);

        Assert.Equal(20f, geometry.GripLength, 0.001);
    }

    [Fact]
    public void Bullwhip_Tapers_AndTheCableDoesNot()
    {
        Assert.Equal(WhipShape.MouseCable.BodyWidth(0f), WhipShape.MouseCable.BodyWidth(1f));
        for (float u = 0.1f; u <= 1f; u += 0.1f)
            Assert.True(WhipShape.Bullwhip.BodyWidth(u) < WhipShape.Bullwhip.BodyWidth(u - 0.1f));
    }

    [Fact]
    public void PointsOnTopOfEachOther_StillGiveUsableNumbers()
    {
        var geometry = new WhipGeometry(WhipStyle.Bullwhip);
        geometry.Update(new Vec2[Rope.PointCount], 1f);

        Assert.True(float.IsFinite(geometry.GripAngle) && float.IsFinite(geometry.TipAngle));
        Assert.True(geometry.Bounds.Contains(Vec2.Zero));
    }
}
