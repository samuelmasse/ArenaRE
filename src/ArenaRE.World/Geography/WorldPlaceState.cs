namespace ArenaRE;

/// <summary>Active building interior, dungeon floor, city seed, break-in, and direction-query state.</summary>
public class WorldPlaceState
{
    private int buildingKind;
    private int activeBuildingIndex = -1;
    private int currentFloorLevel;
    private ushort citySeedWord;
    private uint locationNameSeed;
    private bool isBrokenIn;
    private Vec2i lastWayTile;

    /// <summary>Gets or sets the current 0-based floor level inside a multi-level dungeon.</summary>
    public int CurrentFloorLevel
    {
        get => currentFloorLevel;
        set => currentFloorLevel = Math.Max(0, value);
    }

    /// <summary>Gets a reference to the active interior building kind (1=Palace..7=MagesGuild, 8=Crypt, 11=Tower).</summary>
    public ref int BuildingKind => ref buildingKind;
    /// <summary>Gets a reference to the active index into <see cref="WorldGeography.CityBuildings"/> (-1 if none).</summary>
    public ref int ActiveBuildingIndex => ref activeBuildingIndex;
    /// <summary>Gets a reference to the 16-bit city generation seed word.</summary>
    public ref ushort CitySeedWord => ref citySeedWord;
    /// <summary>Gets a reference to the 32-bit packed world-coordinate ruler/name seed.</summary>
    public ref uint LocationNameSeed => ref locationNameSeed;
    /// <summary>Gets a reference to whether the player broke into the current interior after hours.</summary>
    public ref bool IsBrokenIn => ref isBrokenIn;
    /// <summary>Gets a reference to the last direction-query target tile coordinate.</summary>
    public ref Vec2i LastWayTile => ref lastWayTile;

    /// <summary>Resets interior, floor, seed, and direction-query fields for a fresh start.</summary>
    public void Reset()
    {
        buildingKind = 0;
        activeBuildingIndex = -1;
        currentFloorLevel = 0;
        citySeedWord = 0;
        isBrokenIn = false;
        lastWayTile = default;
    }
}
