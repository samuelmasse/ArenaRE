namespace ArenaRE;

/// <summary>Pre-tick surface light parameters captured immediately after Classic world rendering.</summary>
public readonly record struct ModernSurfaceLightSnapshot(
    bool IsOutdoor,
    bool IsFullDaylight,
    int LightRowLimit,
    int LightRowDark,
    int BehindWallPenalty,
    int ChasmAnimFrame,
    LightTable? ActiveLightTable);
