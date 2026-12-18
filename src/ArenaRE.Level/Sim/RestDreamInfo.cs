namespace ArenaRE;

/// <summary>Main Quest Ria Silmane sleep vision payload triggered after completing rest.</summary>
public readonly record struct RestDreamInfo(
    bool Triggered,
    int FirstDreamTextId,
    int DreamTextId,
    string? MovieName,
    string? SongName);
