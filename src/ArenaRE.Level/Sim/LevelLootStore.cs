namespace ArenaRE;

/// <summary>Owns live floor loot pile containers, loot ECS Ent lifecycle, and map flat updates.</summary>
[Level]
public class LevelLootStore(
    WorldSession session,
    LevelEntArena arena,
    LevelVoxelGrid grid,
    LevelFlatBag flatBag,
    LevelLootBag lootBag,
    LevelLootIndex lootIndex)
{
    private readonly List<LootPileData> piles = [];
    private readonly List<EntMutIdx> pendingDisposals = [];

    /// <summary>Gets all registered loot containers including emptied slots.</summary>
    public IReadOnlyList<LootPileData> Piles => piles;

    /// <summary>Gets the total number of registered loot container slots.</summary>
    public int PileSlotCount => piles.Count;

    /// <summary>Gets the number of active non-empty loot containers on the current floor.</summary>
    public int ActivePileCount
    {
        get
        {
            var count = 0;

            for (var i = 0; i < piles.Count; i++)
            {
                if (!piles[i].IsEmpty)
                    count++;
            }

            return count;
        }
    }

    /// <summary>Returns container <paramref name="index"/> without lazily rolling unrolled map piles.</summary>
    public LootPileData? TryGetRaw(int index) => (uint)index < (uint)piles.Count ? piles[index] : null;

    /// <summary>Appends a container without spawning a floor loot Ent (used for dead actor corpses).</summary>
    public int AddPile(LootPileData pile)
    {
        var idx = piles.Count;
        piles.Add(pile);
        return idx;
    }

    /// <summary>Spawns a floor loot or key Ent at <paramref name="worldPos"/> with sprite <paramref name="flatIndex"/>.</summary>
    public int SpawnPileEntWithFlat(
        Vec3i worldPos,
        string title,
        int gold,
        byte keyId,
        int flatIndex,
        List<InventoryItem> items,
        PilePlaceKind placeKind)
    {
        var idx = piles.Count;
        var pile = new LootPileData(title, gold, keyId, items)
        {
            Tile = new(worldPos.X >> 7, worldPos.Y >> 7),
            FloorLevel = (byte)session.Geography.Place.CurrentFloorLevel,
            PlaceKind = placeKind,
        };
        piles.Add(pile);

        var ent = arena.Alloc();
        ent.Kind = LevelEntKind.LootPile;
        ent.Position = worldPos;
        ent.FlatIndex = flatIndex;
        ent.GoldAmount = gold;
        ent.LootBagIndex = idx;
        ent.LootPile = pile;
        ent.Flags = LevelEntFlags.None;
        ent.IsLootPile = true;
        return idx;
    }

    /// <summary>Returns whether an unlooted map-placed flat occupies (<paramref name="tx"/>, <paramref name="ty"/>).</summary>
    public bool HasUnlootedMapPileAt(int tx, int ty)
    {
        foreach (var kv in lootIndex.Entries)
        {
            var ent = kv.Value;

            if (!ent.IsAlive || (ent.Position.X >> 7) != tx || (ent.Position.Y >> 7) != ty)
                continue;

            var idx = kv.Key;

            if ((uint)idx < (uint)piles.Count)
                return true;
        }

        return false;
    }

    /// <summary>Returns whether any active floor pile exists at (<paramref name="tx"/>, <paramref name="ty"/>).</summary>
    public bool HasPileAtSquare(int tx, int ty)
    {
        var floorLvl = (byte)session.Geography.Place.CurrentFloorLevel;

        for (var i = 0; i < piles.Count; i++)
        {
            var p = piles[i];

            if (!p.IsEmpty && !p.IsCorpse && p.Tile.X == tx && p.Tile.Y == ty && p.FloorLevel == floorLvl)
                return true;
        }

        return false;
    }

    /// <summary>Collects active pile indices at (<paramref name="tx"/>, <paramref name="ty"/>) for <paramref name="place"/>.</summary>
    public int ListPilesAtSquare(int tx, int ty, PilePlaceKind place, List<int> results)
    {
        var floorLvl = (byte)session.Geography.Place.CurrentFloorLevel;
        var added = 0;

        for (var i = 0; i < piles.Count; i++)
        {
            var p = piles[i];

            if (!p.IsEmpty && !p.IsCorpse && p.Tile.X == tx && p.Tile.Y == ty
                && p.FloorLevel == floorLvl && p.PlaceKind == place)
            {
                results.Add(i);
                added++;
            }
        }

        return added;
    }

    /// <summary>Updates the gold component on the live Ent associated with <paramref name="pileIndex"/>.</summary>
    public void UpdateEntGold(int pileIndex, int gold)
    {
        if (lootIndex.TryGet(pileIndex, out var trackedEnt))
            trackedEnt.GoldAmount = gold;
    }

    /// <summary>Removes the live loot Ent for <paramref name="pileIndex"/> and clears its map flat when emptied.</summary>
    public void RemovePileEnt(int pileIndex)
    {
        pendingDisposals.Clear();

        if (lootIndex.TryGet(pileIndex, out var trackedEnt))
            pendingDisposals.Add(trackedEnt);

        var ents = lootBag.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            if (ents[i].LootBagIndex == pileIndex)
                pendingDisposals.Add(ents[i]);
        }

        for (var i = 0; i < pendingDisposals.Count; i++)
            arena.TryDispose(pendingDisposals[i]);

        pendingDisposals.Clear();

        var pile = TryGetRaw(pileIndex);

        if (pile != null && !pile.IsCorpse && !HasPileAtSquare(pile.Tile.X, pile.Tile.Y))
            ClearPileFlatOnMap(pile.Tile.X, pile.Tile.Y);
    }

    /// <summary>Clears all floor piles and disposes every tracked floor pile Ent.</summary>
    public void ClearFloorPiles()
    {
        pendingDisposals.Clear();

        foreach (var tracked in lootIndex.Entries.Values)
            pendingDisposals.Add(tracked);

        var ents = lootBag.Ents;

        for (var i = 0; i < ents.Length; i++)
            pendingDisposals.Add(ents[i]);

        for (var i = 0; i < pendingDisposals.Count; i++)
            arena.TryDispose(pendingDisposals[i]);

        pendingDisposals.Clear();
        piles.Clear();
    }

    /// <summary>Clears backing pile slots when no active piles remain.</summary>
    public bool ClearPileTableIfEmpty()
    {
        if (ActivePileCount != 0)
            return false;

        piles.Clear();
        return true;
    }

    /// <summary>Counts the total number of serialized classic floor pile records currently occupied.</summary>
    public int CountTotalDosRecords()
    {
        var total = 0;

        for (var i = 0; i < piles.Count; i++)
        {
            var p = piles[i];

            if (!p.IsEmpty && !p.IsCorpse && p.KeyId == 0)
                total += (p.Gold > 0 ? 1 : 0) + p.Items.Count;
        }

        return total;
    }

    /// <summary>Serializes all active floor loot piles into a classic 5600-byte save block.</summary>
    public int SerializeFloorPiles(Span<byte> dst) => LevelLootSaveCodec.SerializeFloorPiles(piles, dst);

    /// <summary>Places a treasure pile flat word (<c>0x8000 | flatId</c>) on the wall plane.</summary>
    public ushort PlacePileFlatOnMap(int tx, int ty, uint pileRollsMask, ArenaRng rng)
    {
        var flatSlot = pileRollsMask == LevelLootRules.PileRollsMagicOnlyMask ? 3 : rng.Range(4, 7);
        var flatId = ResolveItemFlatId(flatSlot);
        var mapWord = (ushort)(0x8000u | (uint)(flatId & 0xFF));

        if (grid.InBounds(tx, ty))
            grid.SetWall(tx, ty, mapWord);

        return mapWord;
    }

    /// <summary>Writes wall-plane loot flats for newly dropped piles and removes any static flat at the same tile.</summary>
    public int MarkDroppedPilesOnMap()
    {
        if (grid.Meta.AreaKind == ArenaAreaKind.Wilderness)
            return 0;

        var floorLvl = (byte)session.Geography.Place.CurrentFloorLevel;
        var flatId = ResolveItemFlatId(3);
        var mapWord = (ushort)(0x8000u | (uint)(flatId & 0xFF));
        var marked = 0;

        for (var i = 0; i < piles.Count; i++)
        {
            var pile = piles[i];

            if (!pile.NeedsWallFlatPlacement || pile.IsCorpse || pile.FloorLevel != floorLvl)
                continue;

            pile.NeedsWallFlatPlacement = false;

            if (!grid.InBounds(pile.Tile.X, pile.Tile.Y))
                continue;

            grid.SetWall(pile.Tile.X, pile.Tile.Y, mapWord);
            DisposeStaticFlatsAtTile(pile.Tile.X, pile.Tile.Y);
            marked++;
        }

        return marked;
    }

    private void DisposeStaticFlatsAtTile(int tx, int ty)
    {
        pendingDisposals.Clear();
        var flats = flatBag.Ents;

        for (var i = 0; i < flats.Length; i++)
        {
            var ent = flats[i];

            if ((ent.Flags & LevelEntFlags.EffectFlat) == 0
                && (ent.Position.X >> 7) == tx
                && (ent.Position.Y >> 7) == ty)
            {
                pendingDisposals.Add(ent);
            }
        }

        for (var i = 0; i < pendingDisposals.Count; i++)
            arena.TryDispose(pendingDisposals[i]);

        pendingDisposals.Clear();
    }

    /// <summary>Clears a loot pile's map flat word on the wall or floor plane.</summary>
    public void ClearPileFlatOnMap(int tx, int ty)
    {
        if (!grid.InBounds(tx, ty))
            return;

        if ((grid.GetWall(tx, ty) >> 12) == 8)
            grid.SetWall(tx, ty, 0);
        else
            grid.SetFloor(tx, ty, (ushort)(grid.GetFloor(tx, ty) & 0xFF00));
    }

    /// <summary>Computes the resting elevation for a floor pile placed on tile (<paramref name="tx"/>, <paramref name="ty"/>).</summary>
    public int ComputeTileElevation(int tx, int ty)
    {
        var wallWord = grid.GetWall(tx, ty);
        return (wallWord & 0x8000) == 0 && wallWord != 0
            ? ((wallWord & 0xFF) != (wallWord >> 8) ? grid.GetWallTopHeight(wallWord) : grid.Meta.CeilingHeight)
            : 0;
    }

    /// <summary>Resolves the flat index for a map item slot, falling back to the default treasure flat.</summary>
    public int ResolveItemFlatId(int itemSlot)
    {
        if (grid.Meta.Inf != null && grid.Meta.Inf.ItemFlats.TryGetValue(itemSlot, out var flat))
            return flat;

        return ResolveLootFlatIndex();
    }

    /// <summary>Resolves the default treasure bag flat sprite index for the active level.</summary>
    public int ResolveLootFlatIndex()
    {
        if (grid.Meta.Inf == null)
            return 0;

        if (grid.Meta.Inf.ItemFlats.TryGetValue(4, out var treasureFlat))
            return treasureFlat;

        if (grid.Meta.Inf.ItemFlats.TryGetValue(3, out var equipFlat))
            return equipFlat;

        if (grid.Meta.Inf.ItemFlats.TryGetValue(2, out var bodyFlat))
            return bodyFlat;

        return 0;
    }

    /// <summary>Resolves the 1-based dungeon key ID placed at tile (<paramref name="tx"/>, <paramref name="ty"/>).</summary>
    public byte ResolveKeyIdAt(int tx, int ty)
    {
        var triggers = grid.Annotations.Triggers;

        for (var i = 0; i < triggers.Count; i++)
        {
            var trig = triggers[i];

            if (trig.X != tx || trig.Y != ty || trig.TextIndex < 0 || grid.Meta.Inf == null)
                continue;

            if (grid.Meta.Inf.TextEntries.TryGetValue(trig.TextIndex, out var raw))
            {
                var clean = raw.Trim();

                if (clean.Length > 1 && clean[0] == '+'
                    && byte.TryParse(clean.AsSpan(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                {
                    return parsed;
                }
            }
        }

        return grid.Meta.AreaKind == ArenaAreaKind.StartDungeon ? (byte)10 : (byte)1;
    }
}
