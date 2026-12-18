namespace ArenaRE;

/// <summary>Playthrough-scoped tracker remembering the previously loaded floor and exit tile across level transitions.</summary>
[World]
public class WorldFloorHistory
{
    private LoadedFloorRecord? lastFloor;

    /// <summary>Records metadata for the floor currently entering play.</summary>
    public void RecordLoadedFloor(
        ArenaAreaKind areaKind,
        string canonicalMifName,
        int provinceIndex,
        int locationId,
        uint seed,
        int floorIndex)
    {
        lastFloor = new(areaKind, canonicalMifName, provinceIndex, locationId, seed, floorIndex, null);
    }

    /// <summary>Records the player's exit tile when leaving the currently loaded floor.</summary>
    public void RecordExitTile(Vec2i exitTile)
    {
        if (lastFloor.HasValue)
            lastFloor = lastFloor.Value with { ExitTile = exitTile };
    }

    /// <summary>Compares an incoming floor against the previous floor to determine stair arrival direction and tile.</summary>
    public (bool IsSameLocation, int ArrivalDirection, Vec2i? PreviousTile) InspectPreviousFloor(
        ArenaAreaKind areaKind,
        string canonicalMifName,
        int provinceIndex,
        int locationId,
        uint seed,
        int targetFloorIndex)
    {
        if (!lastFloor.HasValue)
            return (false, 0, null);

        var prev = lastFloor.Value;
        var same = prev.AreaKind == areaKind
            && prev.ProvinceIndex == provinceIndex
            && prev.LocationId == locationId
            && prev.Seed == seed
            && prev.MifName.Equals(canonicalMifName, StringComparison.OrdinalIgnoreCase);

        if (!same)
            return (false, 0, null);

        var direction = targetFloorIndex > prev.FloorIndex
            ? 1
            : targetFloorIndex < prev.FloorIndex
                ? -1
                : 0;
        return (true, direction, prev.ExitTile);
    }

    /// <summary>Clears recorded floor history when resetting playthrough state.</summary>
    public void Reset() => lastFloor = null;
}
