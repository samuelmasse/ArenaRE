namespace ArenaRE;

/// <summary>Finds valid spawn tiles near the player, clears break-in interior flats, and attaches flat creature quest marks.</summary>
[Level]
public class LevelAiPlacement(
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelLootRegistry lootRegistry,
    LevelAiSlotPool pool,
    LevelMagicCreatureRecords creatureMagic,
    LevelMagicEffectSlots effectSlots)
{
    /// <summary>Initializes the derived magic record and saving-throw tiers for a freshly spawned creature.</summary>
    public void InitializeSpawnedCreatureMagic(EntMutIdx ent) => creatureMagic.GetOrCreate(ent);

    /// <summary>Allocates the innate endless regeneration effect slot for regenerating monsters.</summary>
    public void ApplyMonsterRegenerationEffect(EntMutIdx ent, int creatureId)
    {
        var (duration, hpDelta) = creatureId switch
        {
            0x16 => ((ushort)1, (sbyte)1),
            0x0E => ((ushort)2, (sbyte)1),
            0x17 => ((ushort)3, (sbyte)2),
            _ => ((ushort)0, (sbyte)0),
        };

        if (duration == 0)
            return;

        var res = effectSlots.ApplyEffect(
            MagicSpellTarget.ForActor(ent),
            LevelMagicConstants.StatusFlagDrainsMax,
            1,
            duration,
            1,
            ActiveEffectSlot.PhaseBEndlessA);

        if (res.Status == MagicApplyEffectStatus.Applied && (uint)res.SlotIndex < ActiveEffectSlot.SlotCount)
            session.Player.Attributes.ActiveEffects[res.SlotIndex].PhaseA.HpDelta = hpDelta;
    }

    /// <summary>Applies the misaligned creature-segment table write onto the wall plane during humanoid expansion.</summary>
    public void ApplyHumanoidPortraitRngWallSideEffect()
    {
        var renderCarry = session.State.Carryover.Render;
        var baseOffset = renderCarry.SpellPreviewPinnedBlock
            ? 0x2100
            : renderCarry.SubscreenRelocatedPlanes
                ? 0x5F90
                : grid.Meta.AreaKind is ArenaAreaKind.City or ArenaAreaKind.Wilderness
                    ? 0x2100
                    : 0x8910;
        var offPtr = 0x91EE - baseOffset;
        var segPtr = 0x91F0 - baseOffset;
        var remPtr = 0x91F2 - baseOffset;
        var segCell = ((segPtr >> 8) << 7) | ((segPtr & 0xFF) >> 1);

        if ((uint)segCell >= (uint)grid.WallPlane.Length || grid.WallPlane[segCell] == 0)
            return;

        var offCell = ((offPtr >> 8) << 7) | ((offPtr & 0xFF) >> 1);
        var remCell = ((remPtr >> 8) << 7) | ((remPtr & 0xFF) >> 1);
        grid.WallPlane[offCell] = unchecked((ushort)(grid.WallPlane[offCell] + 2));
        var nextRem = unchecked((ushort)(grid.WallPlane[remCell] - 1));
        grid.WallPlane[remCell] = nextRem;

        if (nextRem == 0)
            grid.WallPlane[offCell] = 0;
    }

    /// <summary>Reads a byte at <paramref name="creatureSegOffset"/> from the active creature record segment layout.</summary>
    public byte ReadCreatureSegmentByte(int creatureSegOffset) => creatureMagic.ReadCreatureSegmentByte(creatureSegOffset);

    /// <summary>Searches progressively tighter random offsets around the player for an unoccupied passable square.</summary>
    public bool TryFindFreeSquareNearPlayer(int initialSpread, out int worldX, out int worldY)
    {
        var rng = session.Rng;
        var spread = initialSpread;
        var px = motor.CameraPosition.X;
        var py = motor.CameraPosition.Y;
        var renderedTile = motor.Pose.RenderedPlayerTile;
        var playerSq = (renderedTile.Y << 7) | renderedTile.X;

        while (true)
        {
            for (var tries = 0; tries < LevelAiRules.PlacementMaxTriesPerSpread; tries++)
            {
                var offX = (short)rng.Next() >> spread;
                var offY = (short)rng.Next() >> spread;
                var candX = ((px + offX) & ~0x7F) + 64;
                var candY = ((py + offY) & ~0x7F) + 64;
                var tx = candX >> 7;
                var ty = candY >> 7;

                if (!grid.InBounds(tx, ty))
                    continue;

                var sq = LevelAiRules.PackTileSquare(candX, candY);

                if (sq == playerSq || pool.IsSquareOccupied(sq) || grid.GetWall(tx, ty) != 0)
                    continue;

                if (lootRegistry.HasUnlootedMapPileAt(tx, ty)
                    || grid.GetFloor(tx, ty) >= LevelVoxelGrid.ChasmFloorThreshold)
                {
                    continue;
                }

                worldX = candX;
                worldY = candY;
                return true;
            }

            if (spread <= 0)
            {
                worldX = 0;
                worldY = 0;
                return false;
            }

            spread >>= 1;
        }
    }

    /// <summary>Clears break-in interior quest and shopkeeper flats from the wall plane once an encounter spawns.</summary>
    public void ClearDungeonFlats()
    {
        if (grid.Meta.AreaKind != ArenaAreaKind.Interior || !session.Geography.Place.IsBrokenIn)
            return;

        var inf = grid.Meta.Inf;

        if (inf == null || inf.ItemFlats.Count == 0)
            return;

        Span<bool> clearFlat = stackalloc bool[256];

        if (inf.ItemFlats.TryGetValue(15, out var specialFlat) && (uint)specialFlat < 256u)
            clearFlat[specialFlat] = true;

        for (var itemId = 83; itemId < 83 + 8; itemId++)
        {
            if (inf.ItemFlats.TryGetValue(itemId, out var flatIdx) && (uint)flatIdx < 256u)
                clearFlat[flatIdx] = true;
        }

        var walls = grid.WallPlane;
        var w = grid.Meta.MapSize.X;
        var h = grid.Meta.MapSize.Y;

        for (var y = 0; y < h; y++)
        {
            var row = y << 7;

            for (var x = 0; x < w; x++)
            {
                var word = walls[row | x];

                if ((word >> 12) == 0x8 && clearFlat[word & 0xFF])
                    walls[row | x] = 0;
            }
        }
    }

    /// <summary>Attaches a floor trigger item or key mark from the source tile onto <paramref name="ent"/>.</summary>
    public void AttachFlatCreatureItem(EntMutIdx ent, int flatWorldX, int flatWorldY)
    {
        var tx = flatWorldX >> 7;
        var ty = flatWorldY >> 7;
        var tile = new Vec2i(tx, ty);

        if (grid.Annotations.FiredTriggers.Contains(tile))
            return;

        var triggers = grid.Annotations.Triggers;
        var inf = grid.Meta.Inf;

        if (inf == null)
            return;

        for (var i = 0; i < triggers.Count; i++)
        {
            var trig = triggers[i];

            if (trig.X != tx || trig.Y != ty || trig.TextIndex < 0)
                continue;

            if (!inf.RawTextEntries.TryGetValue(trig.TextIndex, out var text)
                && !inf.TextEntries.TryGetValue(trig.TextIndex, out text))
            {
                continue;
            }

            if (string.IsNullOrEmpty(text) || text[0] != '+')
                continue;

            var parsed = LevelDoorRules.ParseSignedPrefixInt(text, 1, out _);

            if (parsed <= 0)
                continue;

            var origin = ent.ActorSpawnOrigin;
            origin.TriggerMarkIndex = i;
            origin.TriggerMarkItemCode = (ushort)parsed;
            ent.ActorSpawnOrigin = origin;
            grid.Annotations.FiredTriggers.Add(tile);
            break;
        }
    }
}
