namespace ArenaRE;

/// <summary>Walk head-bob, water wave bob, levitation bob, and footstep tracking state for the active player.</summary>
public class PlayerMotorBob
{
    private int walkBobIndex;
    private int headBobOffset;
    private int waterBobOffset;
    private int waterEyeDelta;
    private int lastStepX;
    private int lastStepY;
    private int footstepParity;

    /// <summary>Gets or sets the current 0..7 walk-bob table index.</summary>
    public int WalkBobIndex
    {
        get => walkBobIndex;
        set => walkBobIndex = value;
    }

    /// <summary>Gets or sets vertical head-bob offset in pixels (walk bob plus water eye bob).</summary>
    public int HeadBobOffset
    {
        get => headBobOffset;
        set => headBobOffset = value;
    }

    /// <summary>Gets or sets the 16-step water surface bob offset.</summary>
    public int WaterBobOffset
    {
        get => waterBobOffset;
        set => waterBobOffset = value;
    }

    /// <summary>Gets or sets the 16-step water eye-horizon delta.</summary>
    public int WaterEyeDelta
    {
        get => waterEyeDelta;
        set => waterEyeDelta = value;
    }

    /// <summary>Gets or sets the last recorded footstep world X coordinate.</summary>
    public int LastStepX
    {
        get => lastStepX;
        set => lastStepX = value;
    }

    /// <summary>Gets or sets the last recorded footstep world Y coordinate.</summary>
    public int LastStepY
    {
        get => lastStepY;
        set => lastStepY = value;
    }

    /// <summary>Gets or sets the alternating left/right footstep parity bit.</summary>
    public int FootstepParity
    {
        get => footstepParity;
        set => footstepParity = value;
    }

    /// <summary>Resets transient per-level bob offsets and footstep anchors.</summary>
    public void Reset() => ResetForPlacement(0, 0);

    /// <summary>Resets transient per-level bob offsets while preserving cross-level footstep anchors.</summary>
    public void ResetForPlacement(int carryoverLastStepX, int carryoverLastStepY)
    {
        walkBobIndex = 0;
        headBobOffset = 0;
        waterBobOffset = 0;
        waterEyeDelta = 0;
        lastStepX = carryoverLastStepX;
        lastStepY = carryoverLastStepY;
    }
}
