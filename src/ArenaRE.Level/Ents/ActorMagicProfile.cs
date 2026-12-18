namespace ArenaRE;

/// <summary>Immutable identity and attribute arrays for an actor's active magic simulation record.</summary>
public readonly record struct ActorMagicProfile(
    ushort RecordId,
    byte[] Attrs256,
    byte[] BaseAttrs256,
    byte ClassByte,
    byte RaceOrType);
