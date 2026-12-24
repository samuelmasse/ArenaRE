namespace ArenaRE;

/// <summary>Fixed-step accumulator, classic weapon animation frame, HUD dirty serials, and unload flag.</summary>
public struct PlayFrameTimingState
{
    /// <summary>Accumulated real-time seconds toward the next 18.2 Hz gameplay tick.</summary>
    public double FrameAccumulatorSeconds;

    /// <summary>Current classic weapon animation frame (<c>0</c>=sheathed, <c>30..32</c>=draw/ready, <c>0..29</c>=swing).</summary>
    public int DosWeaponFrame;

    /// <summary>Whether the player weapon is mid-swing.</summary>
    public bool IsWeaponSwinging;

    /// <summary>Whether the weapon sprite class must reload after spell cast hands finish.</summary>
    public bool WeaponClassNeedsReloadAfterCast;

    /// <summary>Last loaded equipped weapon raw type byte (<c>0xFF</c> when unarmed).</summary>
    public byte LastLoadedWeaponType;

    /// <summary>HUD portrait dirty serial captured at the start of the current tick.</summary>
    public int LastTickStartHudDirtySerial;

    /// <summary>Combat low-HP redraw serial observed on the previous tick.</summary>
    public int LastLowHpRedrawSerial;

    /// <summary>Whether the gameplay state has been unloaded during a transition.</summary>
    public bool IsUnloaded;

    /// <summary>Whether the player died before <c>present_screen</c> on the current tick.</summary>
    public bool DiedBeforePresent;
}
