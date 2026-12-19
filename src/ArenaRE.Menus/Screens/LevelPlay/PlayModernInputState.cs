namespace ArenaRE;

/// <summary>Per-frame Modern UI gameplay input snapshot overriding classic 9-zone mouse polling when Modern UI is active.</summary>
public struct PlayModernInputState
{
    /// <summary>Whether Modern UI gameplay input currently drives this frame.</summary>
    public bool HasOverride;

    /// <summary>Continuous movement, jump, and interact input computed from Modern controls.</summary>
    public LevelControlInput Movement;

    /// <summary>Single-frame UI action triggered by Modern controls.</summary>
    public LevelUiAction Action;

    /// <summary>Whether a Modern attack input is held for classic swing stepping.</summary>
    public bool AttackSwingHeld;

    /// <summary>Synthetic swing delta X injected on directional melee attack.</summary>
    public int PendingSwingDx;

    /// <summary>Synthetic swing delta Y injected on directional melee attack.</summary>
    public int PendingSwingDy;
}
