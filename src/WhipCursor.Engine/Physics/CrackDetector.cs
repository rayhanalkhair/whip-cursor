namespace WhipCursor.Engine.Physics;

/// <summary>
/// Reports one crack when the tip gets faster than <see cref="CrackSpeed"/>. The next crack needs the tip
/// to slow down first, and a short pause.
/// </summary>
public sealed class CrackDetector
{
    private const float RearmFraction = 0.5f;
    private const int PauseSteps = Rope.StepsPerSecond / 4;

    private bool _slowedDown = true;
    private int _stepsSinceCrack = PauseSteps;

    /// <summary>Tip speed that cracks, in pixels per second.</summary>
    public float CrackSpeed { get; set; }

    /// <summary>Call once per physics step.</summary>
    public bool Step(float tipSpeed)
    {
        if (_stepsSinceCrack < PauseSteps) _stepsSinceCrack++;
        if (tipSpeed < CrackSpeed * RearmFraction) _slowedDown = true;
        if (!_slowedDown || _stepsSinceCrack < PauseSteps || !(tipSpeed > CrackSpeed)) return false;

        _slowedDown = false;
        _stepsSinceCrack = 0;
        return true;
    }

    /// <summary>No crack for a moment, as if one had just happened.</summary>
    public void Pause() => _stepsSinceCrack = 0;
}
