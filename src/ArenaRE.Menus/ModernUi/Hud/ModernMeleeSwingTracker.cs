namespace ArenaRE;

/// <summary>
/// Tracks rolling recent mouse/stick motion for Mount &amp; Blade style directional melee swings in Modern UI
/// without ever locking camera look, converting instant <c>LMB</c>/<c>RT</c> attacks into Arena's exact 16-sector swings.
/// </summary>
public struct ModernMeleeSwingTracker
{
    private const float RecentDecayTauSec = 0.16f;
    private const float MaxRecentMag = 48f;
    private const float PrimeThreshold = 4.5f;
    private const float CrosshairPipRadius = 14f;
    private const float StickDeadzoneSq = 0.25f * 0.25f;
    private const float LatchSeconds = 0.14f;

    private Vec2 recentMotion;
    private Vec2 primedDirection;
    private int queuedDx;
    private int queuedDy;
    private float latchTimer;
    private int swingToggle;

    /// <summary>Gets whether a melee swing direction is currently primed from recent mouse or stick movement.</summary>
    public readonly bool HasPrimedDirection => primedDirection.LengthSquared > 0.25f;

    /// <summary>Gets the screen-space crosshair directional pip offset in pixels (or zero when unprimed).</summary>
    public readonly Vec2 CrosshairPipOffset => HasPrimedDirection
        ? new(MathF.Round(primedDirection.X * CrosshairPipRadius), MathF.Round(primedDirection.Y * CrosshairPipRadius))
        : Vec2.Zero;

    /// <summary>Clears any rolling directional primer or queued swing state.</summary>
    public void Reset()
    {
        recentMotion = Vec2.Zero;
        primedDirection = Vec2.Zero;
        queuedDx = 0;
        queuedDy = 0;
        latchTimer = 0f;
    }

    /// <summary>Updates rolling look-motion priming and queues an immediate directional swing on attack input.</summary>
    public void Update(
        LevelPlayState play,
        bool attackPressed,
        bool attackDown,
        float forward,
        float strafe,
        Vec2 mouseDelta,
        Vec2 stickLook,
        float dt,
        ref PlayModernInputState modern)
    {
        UpdateRecentMotion(mouseDelta, stickLook, dt);

        var isRaising = play.DosWeaponFrame is >= LevelClassicHudRenderer.WeaponFrameDrawStart
            and < LevelClassicHudRenderer.WeaponFrameReady;
        var isSwinging = play.Runtime.Core.Timing.IsWeaponSwinging || isRaising;

        if (!isSwinging && latchTimer <= 0f && (attackPressed || attackDown))
        {
            if (HasPrimedDirection)
                QueueNormalized(primedDirection);
            else QueueFallbackSwing(forward, strafe);
        }

        Flush(play, dt, ref modern);
    }

    /// <summary>Delivers any still-latched swing delta across 60 fps frames until the 18.2 Hz tick consumes it.</summary>
    public void Flush(LevelPlayState play, float dt, ref PlayModernInputState modern)
    {
        if (latchTimer <= 0f)
            return;

        if (play.Runtime.Core.Timing.IsWeaponSwinging)
        {
            latchTimer = 0f;
            queuedDx = 0;
            queuedDy = 0;
            return;
        }

        modern.AttackSwingHeld = true;

        if (queuedDx != 0 || queuedDy != 0)
        {
            modern.PendingSwingDx = queuedDx;
            modern.PendingSwingDy = queuedDy;
            queuedDx = 0;
            queuedDy = 0;
        }

        latchTimer = MathF.Max(0f, latchTimer - dt);
    }

    private void UpdateRecentMotion(Vec2 mouseDelta, Vec2 stickLook, float dt)
    {
        var decay = MathF.Exp(-MathF.Max(0f, dt) / RecentDecayTauSec);
        recentMotion *= decay;

        if (mouseDelta.LengthSquared > 0f)
            recentMotion += mouseDelta;

        if (stickLook.LengthSquared >= StickDeadzoneSq)
            recentMotion = stickLook * 24f;

        var mag = recentMotion.Length;

        if (mag > MaxRecentMag)
            recentMotion *= MaxRecentMag / mag;

        if (mag >= PrimeThreshold)
            primedDirection = recentMotion / MathF.Max(mag, 1e-4f);
        else primedDirection = Vec2.Zero;
    }

    private void QueueNormalized(Vec2 unitDir)
    {
        queuedDx = (int)MathF.Round(unitDir.X * 96f);
        queuedDy = (int)MathF.Round(unitDir.Y * 96f);
        latchTimer = LatchSeconds;
    }

    private void QueueFallbackSwing(float forward, float strafe)
    {
        if (MathF.Abs(strafe) >= 0.25f)
        {
            queuedDx = strafe > 0f ? 96 : -96;
            queuedDy = 0;
        }
        else if (forward >= 0.25f)
        {
            queuedDx = 0;
            queuedDy = -96;
        }
        else if (forward <= -0.25f)
        {
            queuedDx = 0;
            queuedDy = 96;
        }
        else
        {
            swingToggle ^= 1;
            queuedDx = swingToggle == 0 ? 84 : -84;
            queuedDy = 48;
        }

        latchTimer = LatchSeconds;
    }
}
