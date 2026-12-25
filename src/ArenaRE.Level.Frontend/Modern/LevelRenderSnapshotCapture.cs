namespace ArenaRE;

/// <summary>Stateless capture helpers populating pre-tick door, actor, flat, loot, and projectile snapshots.</summary>
public static class LevelRenderSnapshotCapture
{
    /// <summary>Captures open MAP1 door progress values (0..7) across the active level grid.</summary>
    public static void CaptureOpenDoors(LevelVoxelGrid grid, Dictionary<int, byte> destination)
    {
        destination.Clear();
        var mapW = Math.Clamp(grid.Meta.MapSize.X, 1, LevelVoxelGrid.GridDim);
        var mapD = Math.Clamp(grid.Meta.MapSize.Y, 1, LevelVoxelGrid.GridDim);
        var wallPlane = grid.WallPlane;

        for (var row = 0; row < mapD; row++)
        {
            var rowBase = row << 7;

            for (var col = 0; col < mapW; col++)
            {
                var cellIdx = rowBase | col;
                var word = wallPlane[cellIdx];

                if ((word >> 12) == 0xB)
                    destination[cellIdx] = (byte)((word >> 9) & 0x07);
            }
        }
    }

    /// <summary>Captures live actor pose, animation frame, flags, and color mask or guard rank snapshots.</summary>
    public static void CaptureActorSnapshots(
        ReadOnlySpan<EntMutIdx> ents, List<ActorFrameSnapshot> destination, bool suppressLiveCreatures)
    {
        destination.Clear();

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (!ent.IsAlive)
                continue;

            if (suppressLiveCreatures && ent.Kind == LevelEntKind.Creature)
            {
                var isVisuallyDead = (ent.Flags & LevelEntFlags.Dead) != 0 || ent.AnimFrame == 255;

                if (!isVisuallyDead)
                    continue;
            }

            var colorOrRank = ent.Kind == LevelEntKind.Townsfolk || ent.CreatureTypeId is 100 or 101
                ? LevelRenderMath.ComputeTownsfolkColorMask(ent)
                : (ushort)Math.Clamp(ent.AiState, 0, 255);
            destination.Add(new(
                ent, ent.Position, ent.Heading, ent.CreatureTypeId, ent.AnimFrame, ent.Flags, ent.Kind, colorOrRank));
        }
    }

    /// <summary>Captures live static and effect flat snapshots.</summary>
    public static void CaptureFlatSnapshots(ReadOnlySpan<EntMutIdx> ents, List<FlatFrameSnapshot> destination)
    {
        destination.Clear();

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (ent.IsAlive)
            {
                var ownerSlot = ent.HasEffectOwnerSlot ? ent.EffectOwnerSlot : -1;
                destination.Add(new(ent.Position, ent.FlatIndex, ent.AnimFrame, ent.Flags, ownerSlot));
            }
        }
    }

    /// <summary>Captures live loot pile snapshots.</summary>
    public static void CaptureLootSnapshots(ReadOnlySpan<EntMutIdx> ents, List<LootFrameSnapshot> destination)
    {
        destination.Clear();

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (ent.IsAlive)
                destination.Add(new(ent.Position, ent.FlatIndex));
        }
    }

    /// <summary>Captures live spell and arrow projectile snapshots.</summary>
    public static void CaptureProjectileSnapshots(ReadOnlySpan<EntMutIdx> ents, List<ProjectileFrameSnapshot> destination)
    {
        destination.Clear();

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (ent.IsAlive)
            {
                var projSlot = ent.HasProjectileSlot ? ent.ProjectileSlot : 98;
                var hasLaunch = ent.HasLaunchOrigin;
                var launchCaster = hasLaunch ? ent.LaunchOrigin.CasterSlot : -1;
                destination.Add(new(
                    ent, ent.Position, ent.AnimFrame, ent.FlatIndex, ent.SpellId, ent.AnimTimer,
                    (ent.Flags & LevelEntFlags.Invisible) != 0, projSlot, hasLaunch, launchCaster));
            }
        }
    }

    /// <summary>Copies voxel planes, temp wall slots, leaked shades, and Classic solid caps into snapshot storage.</summary>
    public static void CaptureVoxelPlaneBuffers(
        LevelVoxelGrid grid,
        ushort[] dstWallPlane,
        ushort[] dstFloorPlane,
        ushort[] dstCeilingPlane,
        TempWallEntry[] dstTempWalls,
        ReadOnlySpan<TempWallEntry> tempWalls,
        int activeTempWallCount,
        out int clampedTempWallCount,
        List<TempWallShadeLeak> dstLeakedShades,
        IReadOnlyList<TempWallShadeLeak>? leakedWallShades,
        List<ClassicSolidCapRecord> dstSolidCaps,
        IReadOnlyList<ClassicSolidCapRecord>? solidWallCaps)
    {
        grid.WallPlane.AsSpan().CopyTo(dstWallPlane);
        grid.FloorPlane.AsSpan().CopyTo(dstFloorPlane);
        grid.CeilingPlane.AsSpan().CopyTo(dstCeilingPlane);
        clampedTempWallCount = Math.Clamp(activeTempWallCount, 0, dstTempWalls.Length);

        if (tempWalls.Length > 0)
            tempWalls[..Math.Min(tempWalls.Length, dstTempWalls.Length)].CopyTo(dstTempWalls);
        else dstTempWalls.AsSpan().Clear();

        dstLeakedShades.Clear();

        if (leakedWallShades != null)
            dstLeakedShades.AddRange(leakedWallShades);

        dstSolidCaps.Clear();

        if (solidWallCaps != null)
            dstSolidCaps.AddRange(solidWallCaps);
    }

    /// <summary>Linearly interpolates two world positions unless any axis jumps past <paramref name="snapThreshold"/>.</summary>
    public static Vec3 LerpWithinThreshold(Vec3i prev, Vec3i cur, float t, float snapThreshold)
    {
        var dx = cur.X - prev.X;
        var dy = cur.Y - prev.Y;
        var dz = cur.Z - prev.Z;

        if (MathF.Abs(dx) > snapThreshold || MathF.Abs(dy) > snapThreshold || MathF.Abs(dz) > snapThreshold)
            return new(prev.X, prev.Y, prev.Z);

        return new(prev.X + dx * t, prev.Y + dy * t, prev.Z + dz * t);
    }

    /// <summary>Computes the shortest signed 512-step heading delta from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public static float ShortestHeadingDelta(float from, float to)
    {
        var diff = to - from;
        return diff > 256f ? diff - 512f : (diff < -256f ? diff + 512f : diff);
    }

    /// <summary>Wraps an Arena heading value into the <c>[0, 512)</c> step range.</summary>
    public static float WrapHeading(float heading)
    {
        var wrapped = heading % 512f;
        return wrapped < 0f ? wrapped + 512f : wrapped;
    }
}
