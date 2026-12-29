namespace WhipCursor.Engine.Physics;

/// <summary>Turns uneven frame times into whole physics steps and keeps the leftover for the next frame.</summary>
public sealed class StepClock
{
    /// <summary>A longer pause (sleep, debugger) counts as this much, so it cannot cause a burst of steps.</summary>
    public const double MaxElapsedSeconds = 0.1;

    private double _leftoverSteps;

    /// <summary>Leftover time as a fraction of one step, 0 to 1.</summary>
    public double Fraction => _leftoverSteps;

    public int Advance(double elapsedSeconds)
    {
        if (!double.IsFinite(elapsedSeconds) || elapsedSeconds <= 0) return 0;

        double total = _leftoverSteps + Math.Min(elapsedSeconds, MaxElapsedSeconds) * Rope.StepsPerSecond;
        int steps = (int)Math.Floor(total + 1e-9); // tolerance: a frame of exactly n steps must give n
        _leftoverSteps = Math.Max(0, total - steps);
        return steps;
    }

    public void Reset() => _leftoverSteps = 0;
}
