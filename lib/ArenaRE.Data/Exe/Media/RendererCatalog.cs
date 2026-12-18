namespace ArenaRE;

/// <summary>Classic 3D voxel, HUD counter, lighting, sky, and weather tables unpacked from the Arena executable.</summary>
public readonly record struct RendererCatalog(
    VoxelRendererTables Voxels,
    HudCounterFormats HudFormats,
    LightingTables Lighting,
    SkyAssetNames SkyAssets,
    SkyMotionTables SkyMotion);
