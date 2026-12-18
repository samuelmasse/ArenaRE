namespace ArenaRE;

/// <summary>Player attribute, health, stamina, spell-point, and XP fields stored inside a DOS game-state block.</summary>
public readonly record struct DosSavePlayerVitals(
    byte[] Attrs256,
    byte[] BaseAttrs256,
    short Hp,
    ushort MaxHp,
    ushort Fatigue,
    ushort Sp,
    ushort MaxSp,
    uint Xp);
