namespace ArenaRE;

/// <summary>Movie, music, pre-movie, and optional follow-up asset bindings for a <see cref="VisionRequest"/>.</summary>
public readonly record struct VisionAssets(
    string MovieName,
    string SongName,
    string? PreMovieName,
    int FollowUpTextId,
    string? FollowUpMovieName);
