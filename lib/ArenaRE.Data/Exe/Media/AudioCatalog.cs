namespace ArenaRE;

/// <summary>Music and sound effect tables unpacked from the Arena executable.</summary>
public readonly record struct AudioCatalog(
    OutdoorSongCatalog OutdoorSongs,
    InteriorSongCatalog InteriorSongs,
    SequenceSongCatalog SequenceSongs,
    SoundEffectCatalog SoundEffects);
