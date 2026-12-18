namespace ArenaRE;

/// <summary>Parsed sound slot entry from the @SOUND section of an .INF file.</summary>
public readonly record struct InfSoundEntry(int SoundId, string AssetName);
