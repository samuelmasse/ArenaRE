namespace ArenaRE;

/// <summary>Serializes live ECS actors, corpses, floor loot piles, map loot flats, and spell timers into DOS save blocks.</summary>
[Level]
public class LevelSaveEntSerializer(
    AppArenaContent content,
    LevelLootStore lootStore,
    LevelLootBag lootBag,
    LevelActorBag actorBag,
    LevelActorSlotIndex actorSlots,
    LevelMagicState magicState)
{
    /// <summary>Re-stamps active map/floor loot and key Ents back onto cloned save planes so DOS sees unlooted flats.</summary>
    public void StampActiveLootFlats(ushort[] wallPlane, ushort[] floorPlane, Vec2i mapSize)
    {
        var ents = lootBag.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (!ent.IsAlive)
                continue;

            var pile = lootStore.TryGetRaw(ent.LootBagIndex);

            if (pile != null && pile.IsEmpty)
                continue;

            var tx = ent.Position.X >> 7;
            var ty = ent.Position.Y >> 7;

            if ((uint)tx >= (uint)mapSize.X || (uint)ty >= (uint)mapSize.Y)
                continue;

            var idx = (ty << 7) | tx;

            if (wallPlane[idx] != 0)
            {
                if ((wallPlane[idx] & 0x8000) == 0 && (floorPlane[idx] & 0xFF) == 0)
                    floorPlane[idx] = (ushort)((floorPlane[idx] & 0xFF00) | ((ent.FlatIndex + 1) & 0xFF));
            }
            else wallPlane[idx] = (ushort)(0x8000u | (uint)(ent.FlatIndex & 0xFF));
        }
    }

    /// <summary>Serializes all live townsfolk, creatures, corpses, floor piles, and active spell timers into DOS save buffers.</summary>
    public void SerializeBlocks(
        ReadOnlySpan<int> carryoverSlotFrames,
        out DosActorSlotRecord[] slots,
        out byte[] creatureBlock,
        out byte[] pileBlock,
        out byte pileCount,
        out byte[] timerBlock)
    {
        slots = DosSaveRuntimeMeta.CreateInactiveActorSlots();

        for (var i = 0; i < slots.Length && i < carryoverSlotFrames.Length; i++)
            slots[i] = slots[i] with { Visual = slots[i].Visual with { Frame = (byte)carryoverSlotFrames[i] } };

        creatureBlock = new byte[DosSaveCodec.CreatureBlockBytes];
        SerializeActors(slots, creatureBlock);

        pileBlock = new byte[DosSaveCodec.FloorPileBlockBytes];
        var writtenPiles = lootStore.SerializeFloorPiles(pileBlock);
        pileCount = (byte)Math.Clamp(writtenPiles, 0, byte.MaxValue);

        timerBlock = new byte[DosSaveCodec.SpellTimerBlockBytes];
        LevelSaveSpellTimerCodec.WriteSpellTimers(magicState, actorSlots, timerBlock);
    }

    private void SerializeActors(DosActorSlotRecord[] slots, byte[] creatureBlock)
    {
        var ents = actorBag.Ents;
        var nextTown = 0;
        var nextCreature = 0;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (!ent.IsAlive)
                continue;

            if (ent.Kind == LevelEntKind.Townsfolk)
            {
                var slotIdx = ResolveFreeSlot(ent, slots, 0, DosActorSlotRecord.TownsfolkSlotCount, ref nextTown);

                if (slotIdx >= 0)
                    slots[slotIdx] = LevelSaveCreatureCodec.BuildActorSlot(ent, 0, content.Catalog);

                continue;
            }

            if (ent.Kind != LevelEntKind.Creature)
                continue;

            var creSlotIdx = ResolveFreeSlot(
                ent, slots, DosActorSlotRecord.TownsfolkSlotCount, DosActorSlotRecord.TotalSlotCount, ref nextCreature);

            if (creSlotIdx < 0)
                continue;

            var recIdx = creSlotIdx - DosActorSlotRecord.TownsfolkSlotCount;
            var corpsePile = ent.LootBagIndex >= 0 ? lootStore.TryGetRaw(ent.LootBagIndex) : null;
            slots[creSlotIdx] = LevelSaveCreatureCodec.BuildActorSlot(ent, recIdx, content.Catalog);
            LevelSaveCreatureCodec.WriteCreatureRecord(
                ent,
                corpsePile,
                content.Catalog,
                creatureBlock.AsSpan(recIdx * LevelSaveCreatureCodec.CreatureRecordBytes, LevelSaveCreatureCodec.CreatureRecordBytes));
        }
    }

    private static int ResolveFreeSlot(
        EntMutIdx ent,
        DosActorSlotRecord[] slots,
        int minSlot,
        int maxExclusive,
        ref int cursor)
    {
        if (ent.HasActorSlot && ent.ActorSlot >= minSlot && ent.ActorSlot < maxExclusive && !slots[ent.ActorSlot].IsActive)
            return ent.ActorSlot;

        while (minSlot + cursor < maxExclusive)
        {
            var candidate = minSlot + cursor;
            cursor++;

            if (!slots[candidate].IsActive)
                return candidate;
        }

        return -1;
    }
}
