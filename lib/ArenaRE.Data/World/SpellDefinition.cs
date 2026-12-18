namespace ArenaRE;

/// <summary>Single 85-byte (0x55) spell definition parsed from SPELLS.LST / SPELLSG.xx / SPELLS.xx.</summary>
public readonly record struct SpellDefinition(
    int Index,
    string Name,
    ushort Cost,
    ushort TargetType,
    byte Element,
    ushort Flags,
    byte[] EffectKinds,
    byte[] EffectSubKinds,
    byte[] EffectParams,
    ushort[] BaseMin,
    ushort[] BaseMax,
    ushort[] PerLevelMin,
    ushort[] PerLevelMax,
    ushort[] Divisors,
    ushort[] Durations)
{
    /// <summary>Returns whether this spell slot has a non-empty name.</summary>
    public bool IsDefined => !string.IsNullOrEmpty(Name);
}
