namespace ArenaRE;

/// <summary>Sound priorities and vocalization filenames unpacked from the Arena executable.</summary>
public readonly record struct SoundEffectCatalog(
    byte[] Priorities,
    string[] FightNames,
    string GuardMurderFile,
    string GuardCallFile);
