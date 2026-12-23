namespace ArenaRE;

/// <summary>Dispatches city/wilderness *MENU wall triggers and interior keeper/ruler/mound flat interactions.</summary>
[Level]
public class LevelBuildingMenuDispatch(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelCityDirectory cityDirectory,
    LevelDoorState doorState,
    LevelBuildingTransit transit)
{
    private InteriorSongCatalog InteriorSongs => content.Catalog.Tables.Domains.Media.Audio.InteriorSongs;

    /// <summary>Formats the 3D building interior .MIF filename for <paramref name="buildingKind"/>.</summary>
    public string FormatInteriorFilename(int buildingKind, int variantIndex) =>
        transit.FormatInteriorFilename(buildingKind, variantIndex);

    /// <summary>Returns whether building <paramref name="buildingKind"/> is currently closed.</summary>
    public bool IsBuildingClosed(int buildingKind) => transit.IsBuildingClosed(buildingKind);

    /// <summary>Dispatches a *MENU wall trigger at (<paramref name="tx"/>, <paramref name="ty"/>).</summary>
    public bool DispatchWallTrigger(int tx, int ty, ushort wall)
    {
        if (motor.IsSwimming || grid.Meta.Inf == null || !LevelDoorRules.WithinTriggerDistance(motor.Position, tx, ty))
            return false;

        var wallLo = (byte)(wall & 0xFF);
        var wallHi = (byte)(wall >> 8);

        if ((wallHi & 0x80) == 0 && wallLo != wallHi)
            return false;

        var matchedIndex = FindMenuTextureIndex(grid.Meta.Inf.Metadata.MenuTextureIds, wallLo & 0x3F);

        if (matchedIndex < 0)
            return false;

        var triggerTile = new Vec2i(tx, ty);
        var picked = LevelDoorRules.PackSquare(tx, ty);
        var rotated = (ushort)((picked >> 4) | (picked << 12));
        var variantIndex = ((rotated ^ picked) & 0xFF) % 8;

        var dispatched = false;

        if (grid.Meta.AreaKind == ArenaAreaKind.Interior)
        {
            transit.ExitInteriorToOutside(triggerTile);
            dispatched = true;
        }
        else if (grid.Meta.AreaKind == ArenaAreaKind.City)
            dispatched = DispatchCityMenuTrigger(matchedIndex, variantIndex, triggerTile);
        else if (grid.Meta.AreaKind == ArenaAreaKind.Wilderness)
            dispatched = DispatchWildMenuTrigger(matchedIndex, variantIndex, triggerTile);

        if (dispatched)
            doorState.WallTriggerDispatched = true;

        return dispatched;
    }

    /// <summary>Attempts to interact with an interior keeper, palace ruler, or wilderness dungeon mound flat.</summary>
    public bool TryInteractFlat(int tx, int ty, int flatIdx)
    {
        var inf = grid.Meta.Inf;

        if (inf == null)
            return false;

        var tile = new Vec2i(tx, ty);

        if (grid.Meta.AreaKind == ArenaAreaKind.Interior && !session.Geography.Place.IsBrokenIn)
            return TryInteractInteriorFlat(tile, flatIdx, inf);

        if (grid.Meta.AreaKind == ArenaAreaKind.Wilderness
            && inf.ItemFlats.TryGetValue(LevelDoorRules.KeeperFlatItemId, out var wildDungeonFlat)
            && flatIdx == wildDungeonFlat)
        {
            transit.TriggerEnterDungeon(tile, true);
            return true;
        }

        return false;
    }

    private bool DispatchCityMenuTrigger(int matchedIndex, int variantIndex, Vec2i triggerTile)
    {
        switch (matchedIndex)
        {
            case 0:
                transit.EnterPromptedBuilding(
                    WorldGeography.BuildingKindEquipmentStore, variantIndex, 4, InteriorSongs.Equipment, triggerTile);
                return true;
            case 1:
                transit.TriggerTavern(variantIndex, triggerTile);
                return true;
            case 2:
                transit.EnterPromptedBuilding(
                    WorldGeography.BuildingKindMagesGuild, variantIndex, 1, InteriorSongs.Magic, triggerTile);
                return true;
            case 3:
                transit.EnterPromptedBuilding(
                    WorldGeography.BuildingKindTemple, variantIndex, 3, InteriorSongs.Temple, triggerTile);
                return true;
            case 4:
            case 5:
            case 6:
                transit.TryEnterBuilding(
                    WorldGeography.BuildingKindHouse, variantIndex, InteriorSongs.Sneaking.ToUpperInvariant(), triggerTile);
                return true;
            case 7:
            case 8:
                cityDirectory.ExportCityWildernessBlocks(grid.Meta.MapSize);
                doorState.PendingTransition = LevelTransitionRequest.Simple(LevelTransitionKind.EnterWilderness, triggerTile);
                return true;
            case 9:
                transit.TryEnterBuilding(
                    WorldGeography.BuildingKindNobleHouse, variantIndex, InteriorSongs.Sneaking.ToUpperInvariant(), triggerTile);
                return true;
            case 11:
            case 12:
            case 13:
                transit.TriggerPalace(triggerTile);
                return true;
            default:
                return false;
        }
    }

    private bool DispatchWildMenuTrigger(int matchedIndex, int variantIndex, Vec2i triggerTile)
    {
        switch (matchedIndex)
        {
            case 1:
                transit.TryEnterBuilding(
                    WorldGeography.BuildingKindCrypt,
                    variantIndex,
                    InteriorSongs.Dungeon.ToUpperInvariant(),
                    triggerTile);
                return true;
            case 2:
                transit.TryEnterBuilding(
                    WorldGeography.BuildingKindHouse,
                    variantIndex,
                    InteriorSongs.Sneaking.ToUpperInvariant(),
                    triggerTile);
                return true;
            case 3:
                transit.TriggerTavern(variantIndex, triggerTile);
                return true;
            case 4:
                transit.EnterPromptedBuilding(WorldGeography.BuildingKindTemple, variantIndex, 3, InteriorSongs.Temple, triggerTile);
                return true;
            case 5:
                transit.TryEnterBuilding(
                    WorldGeography.BuildingKindTower,
                    variantIndex,
                    InteriorSongs.Dungeon.ToUpperInvariant(),
                    triggerTile);
                return true;
            case 6:
            case 7:
                var flags = session.State.Save.Meta.SavedLevelFlags;
                session.State.Save.Meta.SavedLevelFlags = (ushort)(flags & ~LevelDoorRules.LevelFlagWilderness);
                doorState.PendingTransition = LevelTransitionRequest.Simple(LevelTransitionKind.EnterCityFromWild, triggerTile);
                return true;
            case 8:
            case 9:
                transit.TriggerEnterDungeon(triggerTile, false);
                return true;
            default:
                return false;
        }
    }

    private bool TryInteractInteriorFlat(Vec2i tile, int flatIdx, InfDescriptor inf)
    {
        var bldKind = session.Geography.Place.BuildingKind;
        var shopKind = LevelDoorRules.BuildingKindToShopKind(bldKind);

        if (shopKind == ArenaShopKind.None)
            return false;

        var isKeeper = inf.ItemFlats.TryGetValue(LevelDoorRules.KeeperFlatItemId, out var keeperFlat) && flatIdx == keeperFlat;
        var isPalaceRuler = bldKind == WorldGeography.BuildingKindPalace && flatIdx <= 1;

        if (isPalaceRuler && session.Geography.Location.ProvinceIndex != LevelDoorRules.ImperialProvinceId)
        {
            doorState.PendingTransition = new(
                LevelTransitionKind.PalaceAudience,
                string.Empty,
                bldKind,
                session.Geography.Place.ActiveBuildingIndex,
                string.Empty,
                false,
                shopKind,
                tile);
            return true;
        }

        if (isKeeper || isPalaceRuler)
        {
            doorState.PendingTransition = new(
                LevelTransitionKind.OpenShopService,
                string.Empty,
                bldKind,
                session.Geography.Place.ActiveBuildingIndex,
                string.Empty,
                false,
                shopKind,
                tile);
            return true;
        }

        return false;
    }

    private static int FindMenuTextureIndex(int[] menuIds, int texId)
    {
        for (var i = 0; i < menuIds.Length; i++)
        {
            if (menuIds[i] == texId)
                return i;
        }

        return -1;
    }
}
