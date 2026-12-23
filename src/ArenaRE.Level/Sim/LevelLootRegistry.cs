namespace ArenaRE;

/// <summary>Level-scoped loot facade coordinating pile storage, spawning, dropping, and inspection.</summary>
[Level]
public class LevelLootRegistry(
    LevelLootStore store,
    LevelLootPileSpawner spawner,
    LevelLootDropService drops,
    LevelLootWindowService window)
{
    /// <summary>Gets the total number of registered loot container slots.</summary>
    public int PileSlotCount => store.PileSlotCount;

    /// <summary>Gets the number of active non-empty loot containers on the current floor.</summary>
    public int ActivePileCount => store.ActivePileCount;

    /// <summary>Gets the most recent loot window click classification.</summary>
    public LootClickKind LastClickKind => window.LastClickKind;

    /// <summary>Gets the most recent clicked loot tile square.</summary>
    public Vec2i LastLootTile => window.LastLootTile;

    /// <summary>Returns whether an unlooted map-placed flat occupies (<paramref name="tx"/>, <paramref name="ty"/>).</summary>
    public bool HasUnlootedMapPileAt(int tx, int ty) => store.HasUnlootedMapPileAt(tx, ty);

    /// <summary>Retrieves loot container <paramref name="index"/>, lazily rolling map-placed piles on first inspection.</summary>
    public LootPileData? TryGet(int index) => spawner.TryGet(index);

    /// <summary>Retrieves loot container <paramref name="index"/> without triggering lazy map-pile RNG rolling.</summary>
    public LootPileData? TryGetRaw(int index) => store.TryGetRaw(index);

    /// <summary>Spawns a map-placed loot Ent without consuming RNG at level load.</summary>
    public int SpawnUnrolledMapLootPile(int tx, int ty, int itemId, int flatIndex) =>
        spawner.SpawnUnrolledMapLootPile(tx, ty, itemId, flatIndex);

    /// <summary>Spawns a map-placed key, corpse, equipment, treasure, or chest loot Ent.</summary>
    public int SpawnMapLootPile(int tx, int ty, int itemId, int flatIndex) =>
        spawner.SpawnMapLootPile(tx, ty, itemId, flatIndex);

    /// <summary>Rolls corpse gold and equipment for a fallen actor without spawning a separate floor flat.</summary>
    public int CreateCorpseLoot(Vec3i worldPos, CreatureDef creature, string? displayName, bool isMonster) =>
        spawner.CreateCorpseLoot(worldPos, creature, displayName, isMonster);

    /// <summary>Spawns an explicit loot pile Ent at <paramref name="worldPos"/> using the default treasure sprite.</summary>
    public int SpawnPileEnt(Vec3i worldPos, string title, int gold, List<InventoryItem> items) =>
        spawner.SpawnPileEnt(worldPos, title, gold, items);

    /// <summary>Generates random treasure piles across the active level's target spots.</summary>
    public int GenerateLevelTreasurePiles() => spawner.GenerateLevelTreasurePiles();

    /// <summary>Tests whether an item can be dropped at tile (<paramref name="tx"/>, <paramref name="ty"/>).</summary>
    public bool CanDropAt(int tx, int ty, bool checkActors, out bool itemWillBeLost) =>
        drops.CanDropAt(tx, ty, checkActors, out itemWillBeLost);

    /// <summary>Drops <paramref name="item"/> onto the floor at <paramref name="worldPos"/>.</summary>
    public int DropItemToFloor(Vec3i worldPos, InventoryItem item) => drops.DropItemToFloor(worldPos, item);

    /// <summary>Drops <paramref name="gold"/> pieces onto the floor at <paramref name="worldPos"/>.</summary>
    public int DropGoldToFloor(Vec3i worldPos, int gold) => drops.DropGoldToFloor(worldPos, gold);

    /// <summary>Writes wall-plane loot flats for newly dropped piles and removes overwritten static flats.</summary>
    public int MarkDroppedPilesOnMap() => store.MarkDroppedPilesOnMap();

    /// <summary>Removes the live loot Ent for <paramref name="pileIndex"/> and clears its map flat when emptied.</summary>
    public void RemovePileEnt(int pileIndex) => store.RemovePileEnt(pileIndex);

    /// <summary>Clears all floor piles and disposes every tracked floor pile Ent.</summary>
    public void ClearFloorPiles() => store.ClearFloorPiles();

    /// <summary>Serializes all active floor loot piles into a classic 5600-byte save block.</summary>
    public int SerializeFloorPiles(Span<byte> dst) => store.SerializeFloorPiles(dst);

    /// <summary>Formats a floor pile gold count using the catalog's singular or plural gold string.</summary>
    public string FormatGoldLabel(int gold) => window.FormatGoldLabel(gold);

    /// <summary>Resolves the named dungeon key prefix for 1-based <paramref name="keyId"/>.</summary>
    public string ResolveKeyName(byte keyId) => window.ResolveKeyName(keyId);

    /// <summary>Formats the empty corpse message for <paramref name="corpseName"/>.</summary>
    public string FormatCorpseEmptyMessage(string corpseName) => window.FormatCorpseEmptyMessage(corpseName);

    /// <summary>Initializes loot window click state for a tile interaction.</summary>
    public void InitLootWindowState(LootClickKind clickKind, byte clickValue, int tx, int ty) =>
        window.InitLootWindowState(clickKind, clickValue, tx, ty);

    /// <summary>Opens a fallen corpse pile, auto-awarding corpse gold and returning remaining item labels.</summary>
    public bool OpenCorpseLoot(int pileIndex, out int goldAwarded, out string statusMessage, out List<string> itemLabels) =>
        window.OpenCorpseLoot(pileIndex, out goldAwarded, out statusMessage, out itemLabels);

    /// <summary>Dispatches a dungeon key pickup, fallen corpse click, or floor treasure pile inspection.</summary>
    public LootWindowResult OpenLootWindow(LootClickKind clickKind, byte clickValue, int tx, int ty) =>
        window.OpenLootWindow(clickKind, clickValue, tx, ty);
}
