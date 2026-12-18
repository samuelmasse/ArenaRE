namespace ArenaRE;

/// <summary>Outdoor music filenames and town arrival jingles unpacked from the Arena executable.</summary>
public readonly record struct OutdoorSongCatalog(
    string Night,
    string Clear,
    string Overcast,
    string Rain,
    string DrySnow,
    string HeavySnow,
    string Water,
    string[] TownArrival);
