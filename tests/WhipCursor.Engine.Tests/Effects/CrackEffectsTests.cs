using WhipCursor.Engine.Effects;
using WhipCursor.Engine.Settings;

namespace WhipCursor.Engine.Tests.Effects;

public class CrackEffectsTests
{
    private static readonly Vec2 Tip = new(400, 300);

    private static CrackEffects NewEffect(WhipStyle style, int seed = 5, float scale = 1f, float direction = 0f)
    {
        var effects = new CrackEffects();
        effects.Add(style, Tip, direction, scale, seed);
        return effects;
    }

    [Fact]
    public void Cable_GivesBolts_AndBullwhipGivesStreaks()
    {
        var zap = NewEffect(WhipStyle.MouseCable);
        var burst = NewEffect(WhipStyle.Bullwhip);

        Assert.Equal(6, zap.Bolts.Count);
        Assert.Empty(zap.Streaks);
        Assert.Empty(burst.Bolts);
        Assert.Equal(14, burst.Streaks.Count);
    }

    [Theory]
    [InlineData(WhipStyle.MouseCable)]
    [InlineData(WhipStyle.Bullwhip)]
    public void SameSeed_GivesTheSamePicture(WhipStyle style)
    {
        var first = NewEffect(style);
        var second = NewEffect(style);
        for (int i = 0; i < 20; i++)
        {
            Assert.Equal(first.Bolts, second.Bolts);
            Assert.Equal(first.Streaks, second.Streaks);
            first.Update(0.01f);
            second.Update(0.01f);
        }
    }

    [Fact]
    public void OtherSeed_GivesOtherStreaks() =>
        Assert.NotEqual(Later(NewEffect(WhipStyle.Bullwhip, seed: 1)).Streaks, Later(NewEffect(WhipStyle.Bullwhip, seed: 2)).Streaks);

    private static CrackEffects Later(CrackEffects effects)
    {
        effects.Update(0.1f);
        return effects;
    }

    [Theory]
    [InlineData(WhipStyle.MouseCable)]
    [InlineData(WhipStyle.Bullwhip)]
    public void Effect_EndsWithinHalfASecond(WhipStyle style)
    {
        var effects = NewEffect(style);
        effects.Update(0.3f);
        Assert.True(effects.IsActive);

        effects.Update(0.2f);

        Assert.False(effects.IsActive);
        Assert.Empty(effects.Bolts);
        Assert.Empty(effects.Streaks);
        Assert.True(effects.Bounds.IsEmpty);
    }

    [Fact]
    public void TwoCracks_AreShownTogether()
    {
        var effects = NewEffect(WhipStyle.MouseCable);
        effects.Update(0.25f);
        effects.Add(WhipStyle.MouseCable, new Vec2(900, 300), 0f, 1f, 6);
        Assert.Equal(12, effects.Bolts.Count);

        effects.Update(0.2f);
        Assert.Equal(6, effects.Bolts.Count);
    }

    [Fact]
    public void Clear_RemovesEverything()
    {
        var effects = NewEffect(WhipStyle.Bullwhip);
        effects.Clear();

        Assert.False(effects.IsActive);
        Assert.Empty(effects.Streaks);
    }

    [Fact]
    public void Streaks_FlyInTheDirectionOfTheCrack()
    {
        var effects = NewEffect(WhipStyle.Bullwhip, direction: MathF.PI / 2f);
        effects.Update(0.1f);

        Assert.True(effects.Streaks.Average(s => s.To.Y) > Tip.Y + 10f);
        Assert.Equal(Tip.X, effects.Streaks.Average(s => s.To.X), 10.0);
    }

    [Theory]
    [InlineData(WhipStyle.MouseCable, 1f)]
    [InlineData(WhipStyle.MouseCable, 2f)]
    [InlineData(WhipStyle.Bullwhip, 1f)]
    [InlineData(WhipStyle.Bullwhip, 2f)]
    public void Bounds_ContainEverythingDrawn(WhipStyle style, float scale)
    {
        var effects = NewEffect(style, scale: scale, direction: 0.7f);
        for (int i = 0; i < 30; i++)
        {
            foreach (var bolt in effects.Bolts)
                foreach (var corner in CrackEffects.BoltOutline)
                {
                    float angle = corner.Angle + bolt.Angle;
                    float reach = (corner.Length + CrackEffects.BoltEdge) * bolt.Size;
                    Assert.True(effects.Bounds.Contains(bolt.Center + Vec2.FromAngle(angle) * reach));
                }
            foreach (var streak in effects.Streaks)
            {
                float edge = streak.Width * CrackEffects.StreakEdgeWidth / 2f;
                foreach (var end in new[] { streak.From, streak.To })
                    for (int k = 0; k < 8; k++)
                        Assert.True(effects.Bounds.Contains(end + Vec2.FromAngle(k * MathF.PI / 4f) * edge));
            }
            effects.Update(0.0125f);
        }
    }
}
