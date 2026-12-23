namespace ArenaRE;

/// <summary>Spawns daytime street townsfolk around the player inside active city bounds.</summary>
[Level]
public class LevelCityTownsfolkSpawner(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelEntArena arena,
    LevelPlayerMotor motor)
{
    /// <summary>Spawns up to <paramref name="count"/> daytime street townsfolk around the player.</summary>
    public void SpawnCityTownsfolk(int count, Vec2i mapSize)
    {
        var skyTime = session.Clock.SkyTime;

        if (skyTime < 0x0100 || skyTime > 0x0300)
            return;

        var rng = session.Rng;
        var maxX = mapSize.X << 7;
        var maxY = mapSize.Y << 7;

        for (var slot = 0; slot < count; slot++)
        {
            if (!TryPickTownsfolkPlacement(rng, maxX, maxY, out var pos, out var heading, out var colorMask))
                return;

            var isFemale = (rng.Next() & 1) != 0;
            var npc = arena.Alloc();
            npc.Kind = LevelEntKind.Townsfolk;
            npc.Position = new(pos.X, pos.Y, 0);
            npc.CreatureTypeId = isFemale ? 101 : 100;
            npc.Heading = heading;
            npc.PaletteSeed = (ushort)colorMask;
            npc.Hp = 10;
            npc.MaxHp = 10;
            npc.AnimFrame = (uint)slot < (uint)session.State.Carryover.ActorSlotFrames.Length
                ? session.State.Carryover.ActorSlotFrames[slot]
                : 0;
            npc.ActorSlot = slot;
            npc.Flags = LevelEntFlags.Animated | (isFemale ? LevelEntFlags.Female : LevelEntFlags.None);
            npc.IsActor = true;
        }
    }

    /// <summary>Spawns daytime wilderness townsfolk when the player's current quadrant is an inhabited settlement block.</summary>
    public void SpawnWildernessTownsfolk(WildernessWindowState window)
    {
        var quarterIdx = (motor.Position.Y >= LevelAiRules.WildQuarterBoundary ? 2 : 0)
            + (motor.Position.X >= LevelAiRules.WildQuarterBoundary ? 1 : 0);
        var loaded = window.LoadedWindowBlocks;

        if ((uint)quarterIdx >= (uint)loaded.Length)
            return;

        var blockId = loaded[quarterIdx];
        var inhabited = content.Catalog.Tables.Domains.LevelSim.WorldGen.InhabitedWildBlockList;

        for (var i = 0; i < inhabited.Length; i++)
        {
            if (inhabited[i] == blockId)
            {
                SpawnCityTownsfolk(
                    LevelAiRules.WildTownsfolkCount,
                    new(LevelVoxelGrid.GridDim, LevelVoxelGrid.GridDim));
                return;
            }
        }
    }

    private bool TryPickTownsfolkPlacement(
        ArenaRng rng,
        int maxX,
        int maxY,
        out Vec2i centeredPos,
        out int heading,
        out int colorMask)
    {
        centeredPos = default;
        heading = 0;
        colorMask = 0;

        var px = motor.Position.X;
        var py = motor.Position.Y;

        for (var attempt = 0; attempt < 512; attempt++)
        {
            if (!TrySampleTownsfolkTile(rng, px, py, maxX, maxY, out centeredPos))
                continue;

            var roll = rng.Next();
            colorMask = roll & 0x7FFF;
            heading = roll & 0x0180;
            return true;
        }

        return false;
    }

    private bool TrySampleTownsfolkTile(ArenaRng rng, int px, int py, int maxX, int maxY, out Vec2i centeredPos)
    {
        var trig = content.Catalog.TrigTables;
        var angle = rng.Next() & 0x01FF;
        var distX = (short)((rng.Next() & 0x03FF) + 0x0800);
        var stepX = (short)((uint)(distX * trig.Sine[angle]) >> 16);
        var distY = (short)((rng.Next() & 0x03FF) + 0x0800);
        var stepY = (short)((uint)(distY * trig.Cosine[angle]) >> 16);
        var candX = (ushort)(px + stepX);

        if ((short)candX < 0 || (short)candX >= (short)maxX)
        {
            centeredPos = default;
            return false;
        }

        var candY = (ushort)(py + stepY);

        if ((short)candY < 0 || (short)candY >= (short)maxY)
        {
            centeredPos = default;
            return false;
        }

        var cx = (candX & ~0x7F) + 64;
        var cy = (candY & ~0x7F) + 64;
        var tx = cx >> 7;
        var ty = cy >> 7;

        if (!grid.InBounds(tx, ty)
            || grid.GetWall(tx, ty) != 0
            || grid.GetFloor(tx, ty) >= LevelVoxelGrid.ChasmFloorThreshold)
        {
            centeredPos = default;
            return false;
        }

        centeredPos = new(cx, cy);
        return true;
    }
}
