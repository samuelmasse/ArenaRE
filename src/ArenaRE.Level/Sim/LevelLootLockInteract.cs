namespace ArenaRE;

/// <summary>Handles locked chest unlocking and floor/ledge key pile pickup interactions.</summary>
[Level]
public class LevelLootLockInteract(
    WorldSession session,
    LevelVoxelGrid grid,
    LevelEntArena arena,
    LevelLootBag lootBag,
    LevelLootRegistry lootRegistry,
    LevelSoundQueue sounds,
    LevelDoorState doorState,
    LevelLockService locks)
{
    /// <summary>Evaluates Open spell or armed lockpick against a locked chest and swaps its flat on unlock.</summary>
    public bool TryUnlockChestAt(EntMutIdx lootEnt, LootPileData pile)
    {
        if (!pile.IsLockedChest)
            return true;

        var tx = lootEnt.Position.X >> 7;
        var ty = lootEnt.Position.Y >> 7;
        var coord = new Vec2i(tx, ty);
        var chestPos = LevelDoorRules.TileCenter(tx, ty);
        var lockRng = ArenaRng.FromSeed(LevelDoorRules.PackSquare(tx, ty));
        var lockLevel = (byte)((lockRng.Next() % 14u) + 1u);

        if (doorState.OpenSpellPower > 0 && locks.TryOpenSpell(lockLevel))
        {
            FinishUnlockChest(lootEnt, pile, chestPos);
            return true;
        }

        _ = locks.RollLockpick(lockLevel);

        if (!locks.IsPilferingArmed)
        {
            locks.ShowLockedDoorMessage(lockLevel);
            return false;
        }

        locks.DisarmLockpick();

        if (locks.HasPickFailedAtPlayerTile())
        {
            locks.ShowActionFailMessage(15);
            return false;
        }

        var roll = locks.RollLockpick(lockLevel);

        if (roll.Succeeded)
        {
            FinishUnlockChest(lootEnt, pile, chestPos);
            return true;
        }

        session.Player.Pack.RecordPickFailedSquare(coord);
        locks.ShowActionFailMessage(15);
        return false;
    }

    /// <summary>Collects a key from a floor/ledge loot pile at <paramref name="tile"/> and removes empty key flats.</summary>
    public bool TryCollectKeyPileAt(Vec2i tile)
    {
        var ents = lootBag.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (!ent.IsAlive || (ent.Position.X >> 7) != tile.X || (ent.Position.Y >> 7) != tile.Y)
                continue;

            var pile = lootRegistry.TryGet(ent.LootBagIndex);

            if (pile == null || pile.KeyId == 0)
                continue;

            var keyId = pile.KeyId;
            pile.KeyId = 0;

            if (session.Player.Pack.TryAddKey(keyId))
                locks.SetPendingModalMessage(locks.FormatKeyMessage(keyId, true));

            grid.Annotations.FiredTriggers.Add(tile);

            if (pile.IsEmpty)
                arena.TryDispose(ent);

            return true;
        }

        return false;
    }

    /// <summary>Awards a dungeon key carried on a creature corpse mark and formats its pickup message.</summary>
    public string CollectCorpseKeyMark(byte keyId)
    {
        session.Player.Pack.TryAddKey(keyId);
        return locks.FormatKeyMessage(keyId, true);
    }

    /// <summary>Relocates a special (+123) creature mark trigger onto the player's current tile.</summary>
    public void RelocateCorpseTriggerMark(int triggerIndex, Vec2i playerTile)
    {
        var triggers = grid.Annotations.Triggers;

        if ((uint)triggerIndex >= (uint)triggers.Count)
            return;

        var old = triggers[triggerIndex];
        triggers[triggerIndex] = new(playerTile.X, playerTile.Y, old.TextIndex, old.SoundIndex);
        grid.Annotations.FiredTriggers.Remove(playerTile);
    }

    private void FinishUnlockChest(EntMutIdx lootEnt, LootPileData pile, Vec3i chestPos)
    {
        pile.IsLockedChest = false;

        if (grid.Meta.Inf != null && grid.Meta.Inf.ItemFlats.TryGetValue(8, out var openChestFlat))
            lootEnt.FlatIndex = openChestFlat;

        sounds.EnqueueAtPlayer("LOCK.VOC", chestPos, 0.85f);
        locks.ShowChestOpenedMessage(15);
    }
}
