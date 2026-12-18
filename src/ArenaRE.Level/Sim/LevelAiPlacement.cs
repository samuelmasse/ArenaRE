namespace ArenaRE;

/// <summary>Finds valid spawn tiles near the player, clears break-in interior flats, and attaches flat creature quest marks.</summary>
[Level]
public class LevelAiPlacement(
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelLootRegistry lootRegistry,
    LevelAiSlotPool pool)
{
    /// <summary>Searches progressively tighter random offsets around the player for an unoccupied passable square.</summary>
    public bool TryFindFreeSquareNearPlayer(int initialSpread, out int worldX, out int worldY)
    {
        var rng = session.Rng;
        var spread = initialSpread;
        var px = motor.CameraPosition.X;
        var py = motor.CameraPosition.Y;
        var playerSq = LevelAiRules.PackTileSquare(px, py);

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
        var triggers = grid.Annotations.Triggers;
        var inf = grid.Meta.Inf;

        for (var i = 0; i < triggers.Count; i++)
        {
            var trig = triggers[i];

            if (trig.X != tx || trig.Y != ty || trig.TextIndex <= 0)
                continue;

            var itemCode = (ushort)trig.TextIndex;

            if (inf != null && inf.TextEntries.TryGetValue(trig.TextIndex, out var text)
                && text.Length > 1 && text[0] == '+')
            {
                var parsed = 0;

                for (var c = 1; c < text.Length && char.IsAsciiDigit(text[c]); c++)
                    parsed = parsed * 10 + (text[c] - '0');

                if (parsed > 0)
                    itemCode = (ushort)parsed;
            }

            var origin = ent.ActorSpawnOrigin;
            origin.TriggerMarkIndex = i;
            origin.TriggerMarkItemCode = itemCode;
            ent.ActorSpawnOrigin = origin;
            break;
        }
    }
}
