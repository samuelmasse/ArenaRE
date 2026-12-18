namespace ArenaRE;

/// <summary>Celestial sprite filenames unpacked from the Arena executable.</summary>
public readonly record struct SkyCelestialAssets(
    string Sun,
    string Moon1,
    string Moon2,
    string Star,
    string Bolt,
    string VolcanoNearDfa,
    string VolcanoFarImg,
    string[] FlashModeNames);
