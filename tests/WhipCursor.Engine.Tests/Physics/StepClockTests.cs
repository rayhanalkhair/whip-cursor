using WhipCursor.Engine.Physics;

namespace WhipCursor.Engine.Tests.Physics;

public class StepClockTests
{
    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    [InlineData(165)]
    [InlineData(500)]
    public void OneSecond_Gives240Steps_AtAnyFrameRate(int framesPerSecond)
    {
        var clock = new StepClock();
        int steps = 0;
        for (int i = 0; i < framesPerSecond; i++) steps += clock.Advance(1.0 / framesPerSecond);

        Assert.InRange(steps, 239, 240);
    }

    [Fact]
    public void LeftoverTime_IsReportedAsAFraction()
    {
        var clock = new StepClock();

        Assert.Equal(1, clock.Advance(1.25 / 240));
        Assert.Equal(0.25, clock.Fraction, 6);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(-1)]
    [InlineData(0)]
    public void BadElapsedTime_IsIgnored(double elapsed) => Assert.Equal(0, new StepClock().Advance(elapsed));

    [Fact]
    public void LongStall_IsCappedAtATenthOfASecond()
    {
        var clock = new StepClock();

        Assert.InRange(clock.Advance(3600), 23, 24);
        Assert.InRange(clock.Fraction, 0, 1);
    }
}
