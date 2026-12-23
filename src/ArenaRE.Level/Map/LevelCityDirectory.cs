namespace ArenaRE;

/// <summary>Populates city building directories and exports WILD001..004 city gates into working files.</summary>
[Level]
public class LevelCityDirectory(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid)
{
    /// <summary>Scans the active city wall plane for Taverns, Stores, Temples, Mages Guilds, and the Palace.</summary>
    public void PopulateCityInfo(CityLocationInfo location, InfDescriptor? inf)
    {
        var buildings = session.Geography.CityBuildings;
        buildings.Clear();

        if (inf == null)
            return;

        if (!session.TextEngine.IsLoaded && content.IsLoaded)
            session.TextEngine.Load();

        var menuIds = inf.Metadata.MenuTextureIds;
        var planSeed = CityLocationRules.ComputeCityPlanSeed(location.Coords.LocalMapPosition);
        var infoRng = ArenaRng.FromSeed(planSeed);
        AccumulateHeaderBuildingCaps(location, infoRng, out var headerTaverns, out var headerStores, out var headerTemples);

        AddTaverns(buildings, location, menuIds, infoRng.Seed, headerTaverns);
        AddEquipmentStores(buildings, location, menuIds, planSeed, headerStores);
        AddTemples(buildings, location, menuIds, planSeed, headerTemples);
        AddMagesGuilds(buildings, location, menuIds);
        AddPalace(buildings, location, menuIds);
    }

    /// <summary>Exports the 4 64x64 quadrants of the active city grid as RLE-compressed WILD001..WILD004 working files.</summary>
    public void ExportCityWildernessBlocks(Vec2i mapSize)
    {
        var width = Math.Clamp(mapSize.X, 1, LevelVoxelGrid.GridDim);
        var depth = Math.Clamp(mapSize.Y, 1, LevelVoxelGrid.GridDim);
        ClearOutOfBoundsWallMargins(width, depth);

        var clampedSize = new Vec2i(width, depth);
        var blockWords = new ushort[RmdChunk.TotalWords];
        var origins = WildernessBlockRules.WildQuadrantOrigins;

        for (var blockIdx = 0; blockIdx < 4; blockIdx++)
        {
            WildernessBlockRules.ExtractCityQuadrant(
                grid.FloorPlane,
                grid.WallPlane,
                grid.CeilingPlane,
                origins[blockIdx],
                clampedSize,
                blockWords);
            var compressed = WildernessBlockRules.CompressWildernessBlock(
                blockWords,
                WildernessBlockRules.WildCompressedDestOffset);
            session.State.Archive.WorkingFiles[$"WILD00{blockIdx + 1}"] = compressed;
        }
    }

    private void AccumulateHeaderBuildingCaps(
        CityLocationInfo location,
        ArenaRng infoRng,
        out int headerTaverns,
        out int headerStores,
        out int headerTemples)
    {
        headerTaverns = 0;
        headerStores = 0;
        headerTemples = 0;

        var worldTables = content.Catalog.Tables.World;
        Span<byte> infoPlan = stackalloc byte[CityPlanRules.CityPlanCells];
        var reserveListIndex = location.Template.IsImperial
            ? session.Geography.LastCityReserveListIndex
            : location.Template.ReserveListIndex;

        if (!location.Template.IsImperial)
            session.Geography.LastCityReserveListIndex = reserveListIndex;

        if (reserveListIndex >= 0)
            CityPlanRules.ReserveCityBlocks(infoPlan, reserveListIndex, worldTables);
        var dim = location.Identity.GridDimension;
        var cellCount = dim * dim;

        for (var i = 0; i < cellCount; i++)
        {
            if (infoPlan[i] != 1)
                infoPlan[i] = 0;
        }

        if (!CityPlanRules.PopulatePlanCells(infoPlan, cellCount, worldTables.CityBlockFillTable, infoRng))
            return;

        for (var row = 0; row < dim; row++)
        {
            for (var col = 0; col < dim; col++)
            {
                var cell = infoPlan[row * dim + col];
                AccumulateCityBlockCounts(cell, worldTables, infoRng, ref headerTaverns, ref headerStores, ref headerTemples);
            }
        }
    }

    private void AccumulateCityBlockCounts(
        byte cell,
        WorldTables worldTables,
        ArenaRng rng,
        ref int tavernCount,
        ref int storeCount,
        ref int templeCount)
    {
        var blockName = CityPlanRules.SelectCityBlockName(cell, worldTables, rng);

        if (blockName == null || !content.Archive.TryReadAllBytes(blockName, out var bytes))
            return;

        const int HeaderOffset = 6;

        if (bytes.Length < HeaderOffset + 0x21)
            return;

        tavernCount += BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(HeaderOffset + 0x1B, 2));
        storeCount += BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(HeaderOffset + 0x1D, 2));
        templeCount += BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(HeaderOffset + 0x1F, 2));
    }

    private void AddTaverns(
        List<CityBuildingInfo> buildings,
        CityLocationInfo location,
        int[] menuIds,
        uint rngSeed,
        int headerTaverns)
    {
        if (!CityBuildingScanRules.TryGetMenuWallWord(menuIds, 1, out var tavernWord))
            return;

        var entries = CityBuildingScanRules.ScanCityBuildings(grid.WallPlane, tavernWord, 0x17, 0x17, false, ArenaRng.FromSeed(rngSeed));
        var limit = !location.Template.IsImperial && headerTaverns > 0 ? Math.Min(headerTaverns, entries.Count) : entries.Count;
        var shopTables = content.Catalog.Tables.Shops;

        for (var i = 0; i < limit; i++)
        {
            var entry = entries[i];
            var name = session.TextEngine.FormatTavernName(entry.First, entry.Second, location.Template.IsWalled);

            if (string.IsNullOrWhiteSpace(name))
                name = $"Tavern #{i + 1}";

            var (lvl, qual, price) = CityBuildingScanRules.RollShopStats(
                WorldGeography.BuildingKindTavern,
                location.Identity.LocationKind,
                Math.Max(1u, entry.EncodedSquare),
                shopTables);
            var placeWord = (uint)entry.EncodedSquare | ((uint)entry.First << 16) | ((uint)entry.Second << 24);
            buildings.Add(new(
                WorldGeography.BuildingKindTavern,
                entry.Tile,
                name,
                lvl,
                qual,
                price,
                string.Empty,
                new(entry.EncodedSquare, placeWord)));
        }
    }

    private void AddEquipmentStores(
        List<CityBuildingInfo> buildings,
        CityLocationInfo location,
        int[] menuIds,
        uint planSeed,
        int headerStores)
    {
        if (!CityBuildingScanRules.TryGetMenuWallWord(menuIds, 0, out var storeWord))
            return;

        var entries = CityBuildingScanRules.ScanCityBuildings(grid.WallPlane, storeWord, 0x14, 0x0A, false, ArenaRng.FromSeed(planSeed));
        var limit = !location.Template.IsImperial && headerStores > 0 ? Math.Min(headerStores, entries.Count) : entries.Count;
        var shopTables = content.Catalog.Tables.Shops;

        for (var i = 0; i < limit; i++)
        {
            var entry = entries[i];
            var storeCtx = new TextExpansionContext();
            storeCtx.Place.TargetPlace = entry.Tile;
            storeCtx.Npc.NpcSeed = (ushort)(entry.EncodedSquare & 0x7FFF);
            var rawName = session.TextEngine.FormatRawStoreName(entry.First, entry.Second);
            var name = rawName.Contains('%')
                ? session.TextEngine.ExpandMacros(rawName, storeCtx, ArenaRng.FromSeed(Math.Max(1u, planSeed)))
                : rawName;

            if (string.IsNullOrWhiteSpace(name))
                name = $"Equipment Store #{i + 1}";

            var (lvl, qual, price) = CityBuildingScanRules.RollShopStats(
                WorldGeography.BuildingKindEquipmentStore,
                location.Identity.LocationKind,
                entry.EncodedSquare,
                shopTables);
            var placeWord = (uint)entry.EncodedSquare | ((uint)entry.First << 16) | ((uint)entry.Second << 24);
            buildings.Add(new(
                WorldGeography.BuildingKindEquipmentStore,
                entry.Tile,
                name,
                lvl,
                qual,
                price,
                rawName,
                new(entry.EncodedSquare, placeWord)));
        }
    }

    private void AddTemples(
        List<CityBuildingInfo> buildings,
        CityLocationInfo location,
        int[] menuIds,
        uint planSeed,
        int headerTemples)
    {
        if (!CityBuildingScanRules.TryGetMenuWallWord(menuIds, 3, out var templeWord))
            return;

        var entries = CityBuildingScanRules.ScanCityBuildings(grid.WallPlane, templeWord, 3, 2, true, ArenaRng.FromSeed(planSeed));
        var idLow = location.Identity.LocationIdLow;

        if (entries.Count > 0 && idLow is 0x02 or 0xE0)
        {
            var first = entries[0];
            entries[0] = idLow == 0x02 ? first with { First = 1, Second = 7 } : first with { First = 2, Second = 8 };
        }

        var limit = !location.Template.IsImperial && headerTemples > 0 ? Math.Min(headerTemples, entries.Count) : entries.Count;

        for (var i = 0; i < limit; i++)
        {
            var entry = entries[i];
            var name = session.TextEngine.FormatTempleName(entry.First, entry.Second);

            if (string.IsNullOrWhiteSpace(name))
                name = $"Temple #{i + 1}";

            var placeWord = (uint)entry.EncodedSquare | ((uint)entry.First << 16) | ((uint)entry.Second << 24);
            buildings.Add(new(
                WorldGeography.BuildingKindTemple,
                entry.Tile,
                name,
                0,
                0,
                0,
                string.Empty,
                new(entry.EncodedSquare, placeWord)));
        }
    }

    private void AddMagesGuilds(List<CityBuildingInfo> buildings, CityLocationInfo location, int[] menuIds)
    {
        if (!CityBuildingScanRules.TryGetMenuWallWord(menuIds, 2, out var guildWord))
            return;

        var guildTiles = CityBuildingScanRules.FindMatchingWallTiles(grid.WallPlane, guildWord);
        var packed = ((uint)location.Coords.MapRow << 16)
            | ((uint)location.Identity.LocationFlags << 8)
            | location.Identity.LocationIdLow;
        var guildSeed = packed + 1000u;

        if (guildSeed == 0)
            guildSeed = 1u;

        var (lvl, qual, price) = CityBuildingScanRules.RollShopStats(
            WorldGeography.BuildingKindMagesGuild,
            location.Identity.LocationKind,
            guildSeed,
            content.Catalog.Tables.Shops);

        for (var i = 0; i < guildTiles.Count; i++)
        {
            var gt = guildTiles[i];
            var sq = (ushort)((gt.Y << 8) | gt.X);
            buildings.Add(new(
                WorldGeography.BuildingKindMagesGuild,
                gt,
                "Mages Guild",
                lvl,
                qual,
                price,
                string.Empty,
                new(sq, guildSeed)));
        }
    }

    private void AddPalace(List<CityBuildingInfo> buildings, CityLocationInfo location, int[] menuIds)
    {
        var palaceTile = CityBuildingScanRules.FindPalaceTile(grid.WallPlane, menuIds);

        if (palaceTile.HasValue)
        {
            var palaceName = location.Template.IsImperial ? "Imperial Palace" : "Palace";
            buildings.Add(new(WorldGeography.BuildingKindPalace, palaceTile.Value, palaceName, 0, 0, 0));
        }
    }

    private void ClearOutOfBoundsWallMargins(int width, int depth)
    {
        var wallPlane = grid.WallPlane;

        if (depth < LevelVoxelGrid.GridDim)
            wallPlane.AsSpan(depth << 7, (LevelVoxelGrid.GridDim - depth) << 7).Clear();

        if (width < LevelVoxelGrid.GridDim)
        {
            var clearCols = LevelVoxelGrid.GridDim - width;

            for (var y = 0; y < depth; y++)
                wallPlane.AsSpan((y << 7) | width, clearCols).Clear();
        }
    }
}
