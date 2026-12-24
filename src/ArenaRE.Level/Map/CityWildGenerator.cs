namespace ArenaRE;

/// <summary>Facade coordinating procedural city generation, wilderness 2x2 streaming, and Start Dungeon exit city setup.</summary>
[Level]
public class CityWildGenerator(
    LevelDescriptor descriptor,
    LevelCityLocationBuilder locBuilder,
    LevelCityBuilder cityBuilder,
    LevelWildernessStreamer wildStreamer)
{
    /// <summary>Wilderness 64x64 block grid dimension.</summary>
    public const int WildGridDim = WildernessBlockRules.WildGridDim;
    /// <summary>Total cells in the deterministic 64x64 wilderness block map.</summary>
    public const int WildGridCells = WildernessBlockRules.WildGridCells;
    /// <summary>World-unit shift per 64-tile wilderness quadrant (0x2000).</summary>
    public const int WildBlockStepUnits = WildernessBlockRules.WildBlockStepUnits;
    /// <summary>Packed location ID sentinel for the Imperial City (0x0100).</summary>
    public const int ImperialCityLocationId = CityLocationRules.ImperialCityLocationId;
    /// <summary>Province index of the Imperial Province (8).</summary>
    public const int ImperialProvinceIndex = CityLocationRules.ImperialProvinceIndex;

    /// <summary>Gets the 64x64 deterministic wilderness block grid.</summary>
    public ReadOnlySpan<byte> WildernessGrid => wildStreamer.Window.WildGrid;

    /// <summary>Gets the current 2x2 wilderness sliding window origin.</summary>
    public Vec2i WildernessOrigin => wildStreamer.Window.Origin;

    /// <summary>Gets the 4 currently loaded 2x2 wilderness quadrant block IDs.</summary>
    public ReadOnlySpan<byte> LoadedWildernessWindow => wildStreamer.Window.LoadedWindowBlocks;

    /// <summary>Gets or sets whether wilderness window streaming is temporarily frozen.</summary>
    public bool IsWildernessFrozen
    {
        get => wildStreamer.Window.IsFrozen;
        set => wildStreamer.Window.IsFrozen = value;
    }

    /// <summary>Attempts to generate a procedural city or wilderness 2x2 chunk window.</summary>
    public bool TryGenerateSpecialArea()
    {
        if (descriptor.AreaKind == ArenaAreaKind.City)
            return cityBuilder.GenerateCity(descriptor.ProvinceIndex, descriptor.LocationId);

        if (descriptor.AreaKind == ArenaAreaKind.Wilderness)
            return wildStreamer.GenerateWilderness(descriptor.ProvinceIndex, descriptor.LocationId);

        return false;
    }

    /// <summary>Updates the 2x2 sliding wilderness window when the player walks across a 64-tile quadrant boundary.</summary>
    public void CheckWildernessWindowShift() =>
        wildStreamer.CheckWildernessWindowShift(descriptor.AreaKind == ArenaAreaKind.Wilderness);

    /// <summary>Computes the home-province exit city for <paramref name="raceIndex"/> when escaping the Start Dungeon.</summary>
    public StartDungeonExitCityInfo ComputeStartDungeonExitCity(int raceIndex) =>
        locBuilder.ComputeStartDungeonExitCity(raceIndex);

    /// <summary>Configures world geography and weather for the player's home-province exit city upon escaping START.MIF.</summary>
    public StartDungeonExitCityInfo SetupStartDungeonExitCity() =>
        locBuilder.SetupStartDungeonExitCity();

    /// <summary>Saves the current wilderness player pose and window origin into <see cref="WorldGeography"/>.</summary>
    public void SaveWildernessState() => wildStreamer.SaveWildernessState();

    /// <summary>Rebuilds city directory metadata for a loaded city save without mutating session RNG.</summary>
    public void RestoreSavedCityContext(InfDescriptor? inf, Vec2i mapSize) =>
        cityBuilder.RestoreSavedCityContext(descriptor.ProvinceIndex, descriptor.LocationId, inf, mapSize);

    /// <summary>Rebuilds the 64x64 wilderness grid and 2x2 sliding window tracking for a loaded wilderness save.</summary>
    public void RestoreSavedWildernessContext(Vec3i playerPos) =>
        wildStreamer.RestoreSavedWildernessContext(playerPos);

    /// <summary>Respawns daytime outdoor townsfolk after a classic in-game save load.</summary>
    public void RespawnSavedOutdoorTownsfolk(Vec2i mapSize)
    {
        if (descriptor.AreaKind == ArenaAreaKind.City)
            cityBuilder.SpawnSavedCityTownsfolk(mapSize);
        else if (descriptor.AreaKind == ArenaAreaKind.Wilderness)
            wildStreamer.SpawnSavedWildernessTownsfolk();
    }

    /// <summary>Scans the 64x64 wilderness grid for the nearest block matching any ID in <paramref name="targetBlockIds"/>.</summary>
    public WildernessNearestBlockResult FindNearestWildernessBlock(ReadOnlySpan<byte> targetBlockIds) =>
        wildStreamer.FindNearestWildernessBlock(targetBlockIds);
}
