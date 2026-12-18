namespace ArenaRE;

/// <summary>Armor restriction and combat/magic capability flags for a humanoid enemy class.</summary>
public readonly record struct HumanoidClassFlags(
    byte MinArmorKind,
    bool WearsNoArmor,
    bool CanCastMagic,
    bool IsStealth,
    bool IsThief,
    bool IsArcher,
    bool IsSorcerer);
