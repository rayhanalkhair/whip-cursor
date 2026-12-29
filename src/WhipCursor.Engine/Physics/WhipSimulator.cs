namespace WhipCursor.Engine.Physics;

/// <summary>How the whip behaves. Lengths and speeds are in DIP; <paramref name="Scale"/> turns them into pixels.</summary>
public readonly record struct WhipBehaviour(float LengthDip, float FlickSpeedDip, int GripSegments, float Scale);

/// <param name="Cracks">Cracks since the previous frame.</param>
/// <param name="CrackPosition">Tip position at the latest of those cracks.</param>
/// <param name="CrackDirection">Direction the tip moved at that moment, in radians.</param>
/// <param name="IsSettled">True when the whip hangs still, so drawing can stop until the mouse moves.</param>
public readonly record struct WhipFrame(int Cracks, Vec2 CrackPosition, float CrackDirection, bool IsSettled);

/// <summary>Feeds mouse positions to the rope at a fixed step rate and reports cracks.</summary>
public sealed class WhipSimulator
{
    private const float GravityDip = 900f;
    private const float SettledSpeedDip = 5f;

    // How fast the tip gets, compared with the flick setting, when the hand does what that setting asks for.
    // Sideways the whip lashes out and the tip gains speed, more so when it is long. Straight up or down it only
    // follows the hand. Measured by playing the same made-up paths through this engine and v0.1.0, so the
    // setting keeps its old numbers.
    private const float SidewaysGain = 1.4f;
    private const float UpDownGain = 0.9f;
    private const float ReferenceLengthDip = 120f;

    // The hand's direction is remembered for about a tenth of a second, because the tip often peaks after it stops.
    private const float HandMemoryPerStep = 0.96f;

    // No hand moves this far or this fast in one frame, so the pointer was moved by a program or changed monitor.
    private const float JumpDip = 800f;
    private const float FastJumpDip = 250f;
    private const float FastJumpSpeedDip = 22000f;

    private readonly StepClock _clock = new();
    private readonly CrackDetector _detector = new();
    private readonly Rope _rope;
    private WhipBehaviour _behaviour;
    private float _sidewaysGain;
    private Vec2 _handMovement; // recent movement sideways (X) and up or down (Y), both without a sign
    private Vec2 _mouse;

    public WhipSimulator(Vec2 mouse, WhipBehaviour behaviour)
    {
        _mouse = mouse;
        _rope = new Rope(mouse, behaviour.LengthDip * behaviour.Scale, behaviour.GripSegments);
        Configure(behaviour);
    }

    public Rope Rope => _rope;

    /// <summary>Applies new settings or a new monitor scale without restarting the whip.</summary>
    public void Configure(WhipBehaviour behaviour)
    {
        _behaviour = behaviour;
        _rope.SetLength(behaviour.LengthDip * behaviour.Scale);
        _rope.GripSegments = behaviour.GripSegments;
        _rope.Gravity = GravityDip * behaviour.Scale;
        _sidewaysGain = SidewaysGain * MathF.Sqrt(behaviour.LengthDip / ReferenceLengthDip);
        _detector.CrackSpeed = behaviour.FlickSpeedDip * behaviour.Scale;
    }

    /// <summary>Hangs the whip at rest from a new place. It cannot crack for a moment after.</summary>
    public void Reset(Vec2 mouse)
    {
        _mouse = mouse;
        _rope.Reset(mouse);
        _handMovement = Vec2.Zero;
        _detector.Pause();
        _clock.Reset();
    }

    public WhipFrame Advance(Vec2 mouse, double elapsedSeconds)
    {
        // After a long pause nobody knows how the mouse got here, so it is not played as one fast move.
        bool movedDuringPause = elapsedSeconds > StepClock.MaxElapsedSeconds && mouse != _mouse;
        if (movedDuringPause || IsJump((mouse - _mouse).Length / _behaviour.Scale, elapsedSeconds))
        {
            Reset(mouse);
            return new WhipFrame(0, _rope.Tip, 0f, IsSettled: false); // the whip moved, so it must be drawn again
        }

        double leftover = _clock.Fraction;
        int steps = _clock.Advance(elapsedSeconds);
        double frameSteps = steps + _clock.Fraction - leftover;
        int cracks = 0;
        var crackPosition = Vec2.Zero;
        float crackDirection = 0f;
        for (int i = 1; i <= steps; i++)
        {
            // Where the mouse was at the moment of this step, so the result does not depend on the frame rate.
            float progress = (float)Math.Clamp((i - leftover) / frameSteps, 0, 1);
            var hand = Vec2.Lerp(_mouse, mouse, progress);
            var moved = hand - _rope.Points[0];
            _handMovement = _handMovement * HandMemoryPerStep + new Vec2(MathF.Abs(moved.X), MathF.Abs(moved.Y));
            _rope.Step(hand);

            var velocity = _rope.TipVelocity;
            if (!_detector.Step(velocity.Length / TipGain())) continue;
            cracks++;
            crackPosition = _rope.Tip;
            crackDirection = velocity.Angle;
        }
        _mouse = mouse;

        bool settled = _rope.Points[0] == mouse && _rope.MaxSpeed < SettledSpeedDip * _behaviour.Scale;
        return new WhipFrame(cracks, crackPosition, crackDirection, settled);
    }

    /// <summary>
    /// The pose to draw now: between the last two steps, then moved so it hangs exactly from the pointer.
    /// <paramref name="pose"/> needs <see cref="Rope.PointCount"/> places.
    /// </summary>
    public void GetPose(Span<Vec2> pose)
    {
        _rope.Interpolate((float)_clock.Fraction, pose);
        var offset = _mouse - pose[0];
        for (int i = 0; i < pose.Length; i++) pose[i] += offset;
        pose[0] = _mouse;
    }

    private float TipGain()
    {
        float total = _handMovement.Length;
        if (total < 1e-3f) return _sidewaysGain;
        float upDown = 1f - _handMovement.X / total;
        return _sidewaysGain + (UpDownGain - _sidewaysGain) * upDown * upDown;
    }

    private static bool IsJump(float distanceDip, double elapsedSeconds) =>
        distanceDip > JumpDip
        || (distanceDip > FastJumpDip && distanceDip > FastJumpSpeedDip * elapsedSeconds);
}
