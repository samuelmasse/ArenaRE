namespace ArenaRE;

/// <summary>Gameplay state snapshot passed to <see cref="AppAudio.SelectAreaMusicTrack(ArenaMusicContext)"/>.</summary>
public readonly record struct ArenaMusicContext(
    ArenaMusicLocation Location,
    ArenaMusicFlags Flags,
    int RandomRoll);
