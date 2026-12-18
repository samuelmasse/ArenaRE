namespace ArenaRE;

/// <summary>Level-wide directives parsed from *KEYWORD lines inside an .INF file.</summary>
public readonly record struct InfMetadata(
    int CeilingHeight,
    int CeilingWallScale,
    bool HasFog,
    int CeilingTextureId,
    int DryChasmTextureId,
    int WetChasmTextureId,
    int LavaChasmTextureId,
    int LevelUpTextureId,
    int LevelDownTextureId,
    int TopTextureId,
    int[] BoxSideTextureIds,
    int[] BoxCapTextureIds,
    int[] MenuTextureIds);
