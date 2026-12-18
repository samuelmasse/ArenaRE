namespace ArenaRE;

/// <summary>Selected elemental projectile flat and caster hand animation metadata.</summary>
/// <param name="FlatBase">Base impact flat index (in-flight flat adds +12).</param>
/// <param name="DelayPlusOne">Launch delay plus one tick.</param>
/// <param name="HandAnimFile">Elemental caster-hand animation CFA filename.</param>
public readonly record struct MagicHandAnimChoice(byte FlatBase, ushort DelayPlusOne, string HandAnimFile);
