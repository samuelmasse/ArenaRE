namespace ArenaRE;

/// <summary>Logical target address identifying whether an active effect targets the player or a specific creature record.</summary>
/// <param name="Offset">Target record offset or creature magic record identifier.</param>
/// <param name="Segment">Target record segment selector.</param>
public readonly record struct EffectTargetAddress(ushort Offset, ushort Segment);
