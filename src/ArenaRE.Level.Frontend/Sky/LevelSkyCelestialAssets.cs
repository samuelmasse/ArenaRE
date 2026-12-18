namespace ArenaRE;

/// <summary>Loaded celestial sprite graphics, star sprites, lightning sprites, and celestial flags.</summary>
public struct LevelSkyCelestialAssets
{
    /// <summary>Whether celestial sprite assets have been loaded.</summary>
    public bool SkyGraphicsLoaded;
    /// <summary>Whether the 40-entry starfield has been built.</summary>
    public bool StarFieldBuilt;
    /// <summary>Whether to replicate classic secondary moon phase buffer behavior.</summary>
    public bool SimulateDosMoon2PhaseBug;
    /// <summary>Decoded solar disc sprite.</summary>
    public ImgGraphic? SunImage;
    /// <summary>Decoded primary moon animated asset.</summary>
    public DfaGraphic? Moon1Dfa;
    /// <summary>Decoded secondary moon animated asset.</summary>
    public DfaGraphic? Moon2Dfa;
    /// <summary>Decoded 8 star sprite images.</summary>
    public ImgGraphic?[] StarImages;
    /// <summary>Decoded 6 lightning bolt animated sprites.</summary>
    public CfaGraphic?[] BoltSprites;
}
