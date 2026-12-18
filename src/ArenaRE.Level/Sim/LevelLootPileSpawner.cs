namespace ArenaRE;

/// <summary>Spawns map-placed loot, corpse containers, and random level treasure piles.</summary>
[Level]
public class LevelLootPileSpawner(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelLootStore store,
    LevelLootPileRoller pileRoller,
    LevelLootCorpseRoller corpseRoller)
{
    private readonly List<byte> takenPileSpots = [];

    /// <summary>Retrieves container <paramref name="index"/>, lazily rolling map-placed piles on first inspection.</summary>
    public LootPileData? TryGet(int index)
    {
        var pile = store.TryGetRaw(index);

        if (pile != null && pile.IsUnrolledMapPile)
            pileRoller.RollUnrolledMapPile(pile);

        return pile;
    }

    /// <summary>Spawns a map-placed loot Ent without consuming RNG at level load (rolls on first inspection).</summary>
    public int SpawnUnrolledMapLootPile(int tx, int ty, int itemId, int flatIndex)
    {
        if (itemId == 1)
            return SpawnMapLootPile(tx, ty, itemId, flatIndex);

        var pos = new Vec3i(tx * 128 + 64, ty * 128 + 64, store.ComputeTileElevation(tx, ty));
        var title = GetMapItemTitle(itemId);
        var idx = store.SpawnPileEntWithFlat(pos, title, 0, 0, flatIndex, [], pileRoller.DeterminePilePlaceKind());
        var pile = store.Piles[idx];
        pile.IsUnrolledMapPile = true;
        pile.MapItemId = itemId;
        ApplyMapItemRoleFlags(pile, itemId, title);
        return idx;
    }

    /// <summary>Spawns a map-placed key, corpse, equipment, treasure, or chest loot Ent with rolled contents.</summary>
    public int SpawnMapLootPile(int tx, int ty, int itemId, int flatIndex)
    {
        var pos = new Vec3i(tx * 128 + 64, ty * 128 + 64, store.ComputeTileElevation(tx, ty));
        var placeKind = pileRoller.DeterminePilePlaceKind();

        if (itemId == 1)
        {
            var keyId = store.ResolveKeyIdAt(tx, ty);
            var keyTitle = $"{ResolveKeyName(keyId)} Key";
            return store.SpawnPileEntWithFlat(pos, keyTitle, 0, keyId, flatIndex, [], placeKind);
        }

        var items = new List<InventoryItem>();
        pileRoller.RollMapPileContents(itemId, out var gold, items);
        var title = GetMapItemTitle(itemId);
        var idx = store.SpawnPileEntWithFlat(pos, title, gold, 0, flatIndex, items, placeKind);
        ApplyMapItemRoleFlags(store.Piles[idx], itemId, title);
        return idx;
    }

    /// <summary>Rolls corpse gold and equipment for a fallen actor without spawning a separate floor flat.</summary>
    public int CreateCorpseLoot(Vec3i worldPos, CreatureDef creature, string? displayName, bool isMonster)
    {
        var items = new List<InventoryItem>();
        corpseRoller.RollCorpseLoot(creature, session.Rng, isMonster, out var gold, items);

        if (gold == 0 && items.Count == 0)
            return -1;

        var corpseTitle = string.IsNullOrEmpty(displayName) ? creature.Name : displayName;
        var pile = new LootPileData($"{corpseTitle} Corpse", gold, 0, items)
        {
            Tile = new(worldPos.X >> 7, worldPos.Y >> 7),
            FloorLevel = (byte)session.Geography.Place.CurrentFloorLevel,
            PlaceKind = pileRoller.DeterminePilePlaceKind(),
            IsCorpse = true,
            CorpseName = corpseTitle,
        };
        return store.AddPile(pile);
    }

    /// <summary>Spawns an explicit loot pile Ent at <paramref name="worldPos"/> using the default treasure sprite.</summary>
    public int SpawnPileEnt(Vec3i worldPos, string title, int gold, List<InventoryItem> items) =>
        store.SpawnPileEntWithFlat(
            worldPos,
            title,
            gold,
            0,
            store.ResolveLootFlatIndex(),
            items,
            pileRoller.DeterminePilePlaceKind());

    /// <summary>Generates floor treasure records on demand at (<paramref name="tx"/>, <paramref name="ty"/>).</summary>
    public int GenerateSquareTreasurePile(int tx, int ty, ArenaRng rng)
    {
        var placeKind = pileRoller.DeterminePilePlaceKind();
        var climate = session.Geography.Weather.ClimateCode;
        var floorLvl = (byte)session.Geography.Place.CurrentFloorLevel;
        var rollsMask = pileRoller.RollPileTreasureKinds(placeKind, rng);

        if (rollsMask == 0)
            return -1;

        var gold = 0;
        var items = new List<InventoryItem>();
        pileRoller.RollPileContentsFromMask(rollsMask, placeKind, climate, floorLvl, rng, ref gold, items);

        if (gold == 0 && items.Count == 0)
            return -1;

        var pos = new Vec3i(tx * 128 + 64, ty * 128 + 64, 0);
        var flatIdx = store.ResolveItemFlatId(rollsMask == LevelLootRules.PileRollsMagicOnlyMask ? 3 : 4);
        var idx = store.SpawnPileEntWithFlat(pos, "Treasure Pile", gold, 0, flatIdx, items, placeKind);
        var pile = store.Piles[idx];
        pile.Tile = new(tx, ty);
        pile.FloorLevel = floorLvl;
        pile.PlaceKind = placeKind;
        return idx;
    }

    /// <summary>Generates random treasure piles across the active level's target spots.</summary>
    public int GenerateLevelTreasurePiles()
    {
        takenPileSpots.Clear();

        if (store.CountTotalDosRecords() >= LevelLootRules.MaxDosFloorPiles || !CanGenerateInteriorPiles())
            return 0;

        var spots = grid.Annotations.Targets;

        if (spots.Count <= 1)
            return 0;

        var rng = session.Rng;
        var limit = LevelLootRules.ComputeLevelPileLimit(spots.Count);
        var floorLvl = (byte)session.Geography.Place.CurrentFloorLevel;
        var climate = session.Geography.Weather.ClimateCode;
        var spawned = 0;

        for (var round = 0; round < limit; round++)
        {
            store.ClearPileTableIfEmpty();
            var placeKind = pileRoller.DeterminePilePlaceKind();
            var rollsMask = pileRoller.RollPileTreasureKinds(placeKind, rng);

            if (rollsMask == 0)
            {
                rng.Range(4, 7);
                continue;
            }

            if (!TryPickPileSpot(spots, rng, out var packedSquare))
                break;

            if (SpawnTreasureAtSpot(packedSquare, rollsMask, placeKind, climate, floorLvl, rng))
                spawned++;
        }

        return spawned;
    }

    private bool SpawnTreasureAtSpot(
        ushort packedSquare,
        uint rollsMask,
        PilePlaceKind placeKind,
        byte climate,
        byte floorLvl,
        ArenaRng rng)
    {
        var tile = DosFloorPileRecord.UnpackSquare(packedSquare);
        var gold = 0;
        var items = new List<InventoryItem>();
        pileRoller.RollPileContentsFromMask(rollsMask, placeKind, climate, floorLvl, rng, ref gold, items);

        if ((gold > 0 || items.Count > 0) && grid.InBounds(tile.X, tile.Y))
        {
            var flatWord = store.PlacePileFlatOnMap(tile.X, tile.Y, rollsMask, rng);
            var pos = new Vec3i(tile.X * 128 + 64, tile.Y * 128 + 64, 0);
            var idx = store.SpawnPileEntWithFlat(pos, "Treasure Pile", gold, 0, flatWord & 0xFF, items, placeKind);
            var pile = store.Piles[idx];
            pile.Tile = tile;
            pile.FloorLevel = floorLvl;
            pile.PlaceKind = placeKind;
            return true;
        }

        store.PlacePileFlatOnMap(tile.X, tile.Y, rollsMask, rng);
        return false;
    }

    private bool CanGenerateInteriorPiles()
    {
        if (grid.Meta.AreaKind != ArenaAreaKind.Interior)
            return true;

        var bldg = session.Geography.Place.BuildingKind;
        return bldg == WorldGeography.BuildingKindNobleHouse
            || bldg == WorldGeography.BuildingKindTower
            || session.Geography.Place.IsBrokenIn;
    }

    private bool TryPickPileSpot(IReadOnlyList<Vec2i> spots, ArenaRng rng, out ushort packedSquare)
    {
        packedSquare = 0;
        var upperBound = spots.Count - 1;

        if (upperBound <= 0 || !HasUntakenSpot(spots, upperBound))
            return false;

        var cycle = new LootRngCycleDetector(rng);

        while (true)
        {
            var rolled = rng.Range(0, upperBound);
            var code = (byte)(((rolled & 0xFF) + LevelLootRules.TakenSpotBaseCode) & 0xFF);

            if (!takenPileSpots.Contains(code))
            {
                takenPileSpots.Add(code);
                var pt = spots[rolled];

                if (pt.X != 0xFF)
                {
                    packedSquare = DosFloorPileRecord.PackSquare(pt.X, pt.Y);
                    return true;
                }
            }

            if (cycle.CheckCycled(rng))
                return false;
        }
    }

    private bool HasUntakenSpot(IReadOnlyList<Vec2i> spots, int upperBound)
    {
        for (var c = 0; c < upperBound; c++)
        {
            var code = (byte)(((c & 0xFF) + LevelLootRules.TakenSpotBaseCode) & 0xFF);

            if (!takenPileSpots.Contains(code) && spots[c].X != 0xFF)
                return true;
        }

        return false;
    }

    private string ResolveKeyName(byte keyId)
    {
        if (keyId == 0)
            return "Key";

        var keyNames = content.Catalog.Tables.Items.KeyNames;
        return keyNames.Length >= LevelLootRules.KeyNameCount
            ? keyNames[(keyId - 1) % LevelLootRules.KeyNameCount]
            : $"Key #{keyId}";
    }

    private static string GetMapItemTitle(int itemId) => itemId switch
    {
        2 => "Dead Body",
        3 => "Equipment Pile",
        7 or 8 => "Treasure Chest",
        _ => "Treasure Pile",
    };

    private static void ApplyMapItemRoleFlags(LootPileData pile, int itemId, string title)
    {
        if (itemId == 2)
        {
            pile.IsCorpse = true;
            pile.CorpseName = title;
        }
        else if (itemId == 7)
            pile.IsLockedChest = true;
    }
}
