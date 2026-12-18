namespace ArenaRE;

/// <summary>Metadata for a single asset mounted in <see cref="ArenaArchive"/>.</summary>
public readonly record struct ArenaArchiveEntry(string Name, int Size, bool IsLooseOverride, bool IsEncryptedInBsa);
