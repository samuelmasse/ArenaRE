namespace ArenaRE;

/// <summary>Captures complete live level geometry, automap, STATES, lights, actors, piles, and timers for DOS saves.</summary>
[Level]
public class LevelSaveCollector(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelAutomapPersistence automap,
    LevelSaveEntSerializer entSerializer)
{
    private const ushort OutOfBoundsWallSentinel = 0xE000;

    /// <summary>Flushes automap/STATES and captures full level save inputs without mutating live level state or RNG.</summary>
    public void CaptureSaveInputs(
        ReadOnlySpan<ushort> packedLights,
        int playerLightRadius,
        int lightReach,
        out WorldSaveLevelInput levelInput,
        out WorldSaveExtras extras)
    {
        automap.PersistCurrentLevel();
        FlushStatesWorkingFile();

        var mapSize = grid.Meta.MapSize;
        var (wallCopy, floorCopy, ceilCopy) = CloneMapPlanes(mapSize);
        entSerializer.StampActiveLootFlats(wallCopy, floorCopy, mapSize);
        entSerializer.SerializeBlocks(
            session.State.Carryover.ActorSlotFrames,
            out var actorSlots,
            out var creatureBlock,
            out var pileBlock,
            out var pileCount,
            out var timerBlock);

        var meta = session.State.Save.Meta;
        levelInput = new(
            wallCopy,
            floorCopy,
            ceilCopy,
            motor.Position,
            motor.Heading,
            meta.SavedInfName,
            mapSize,
            meta.SavedMapFlags);

        var view = BuildEngineViewData(packedLights, playerLightRadius, lightReach);
        var runtimeMeta = BuildRuntimeMeta(pileCount, actorSlots);
        extras = new(
            meta.SavedLevelFlags,
            grid.Annotations.BuildPersistedLocks(),
            grid.Annotations.BuildPersistedTriggers(),
            creatureBlock,
            pileBlock,
            timerBlock,
            null,
            new WorldSaveExtendedState(view, runtimeMeta));
    }

    private (ushort[] Wall, ushort[] Floor, ushort[] Ceil) CloneMapPlanes(Vec2i mapSize)
    {
        var isOutdoors = grid.Meta.AreaKind is ArenaAreaKind.City or ArenaAreaKind.Wilderness;
        var wallCopy = ClonePlaneWithMargins(grid.WallPlane, mapSize, OutOfBoundsWallSentinel);
        var floorCopy = ClonePlaneWithMargins(grid.FloorPlane, mapSize, 0);
        var ceilCopy = isOutdoors
            ? ClonePlaneWithMargins(grid.CeilingPlane, mapSize, 0)
            : new ushort[LevelVoxelGrid.GridCells];
        return (wallCopy, floorCopy, ceilCopy);
    }

    private void FlushStatesWorkingFile()
    {
        var geo = session.Geography;

        if (!DosCompanionCodec.IsStatesKept(geo.Location.LocationKind, geo.Location.LocationId))
            return;

        var workingFiles = session.State.Archive.WorkingFiles;

        if (!workingFiles.TryGetValue("STATES", out var statesBuf) || statesBuf.Length < DosSaveCodec.StatesFileBytes)
        {
            statesBuf = new byte[DosSaveCodec.StatesFileBytes];
            workingFiles["STATES"] = statesBuf;
        }

        var recIdx = DosCompanionCodec.ComputeStatesRecordIndex(
            geo.Location.ProvinceIndex,
            geo.Location.LocationId,
            geo.Place.CurrentFloorLevel);
        DosCompanionCodec.WriteStatesRecord(
            statesBuf,
            recIdx,
            grid.Annotations.BuildPersistedTriggers(),
            grid.Annotations.BuildPersistedLocks());
    }

    private DosSaveEngineViewData BuildEngineViewData(ReadOnlySpan<ushort> packedLights, int playerLightRadius, int lightReach)
    {
        var geo = session.Geography;
        var savedExtras = session.State.Save.Extras;
        var lights = BuildLightsList(packedLights);
        var targets = new List<Vec2i>(grid.Annotations.Targets);
        var walkSpeed = (ushort)Math.Clamp(20 + session.Player.Vitals.Derived.Combat.SpeedMod, 20, 64);
        var turnSpeed = (ushort)(walkSpeed >= 30 ? 19 : 17);
        var resolvedLightReach = lightReach > 0 ? lightReach : DosSaveEngineLimits.Default.LightReach;
        var resolvedPlayerRadius = playerLightRadius > 0 ? playerLightRadius : DosSaveEngineLimits.Default.PlayerLightRadius;
        var limits = new DosSaveEngineLimits(
            walkSpeed,
            turnSpeed,
            DosSaveEngineLimits.Default.DrawReach,
            (ushort)Math.Clamp(resolvedLightReach, 128, ushort.MaxValue),
            (ushort)Math.Clamp(resolvedPlayerRadius, 64, ushort.MaxValue));

        var levelFile = WorldSaveLocationMapper.ResolveEngineLevelFile(geo, savedExtras.SavedLevelFile);
        var levelName = !string.IsNullOrWhiteSpace(savedExtras.SavedLevelName)
            ? savedExtras.SavedLevelName
            : $"level{geo.Place.CurrentFloorLevel + 1}";
        var mifHeader = ResolveMifHeader(savedExtras.SavedMifHeader);
        return new(levelName, levelFile, mifHeader, limits, lights, targets);
    }

    private List<MifLight> BuildLightsList(ReadOnlySpan<ushort> packedLights)
    {
        var count = packedLights.Length / 3;

        if (count > 0)
        {
            var lights = new List<MifLight>(count);
            var seen = new HashSet<uint>(count);

            for (var i = 0; i < count; i++)
            {
                var x = packedLights[i * 3];
                var y = packedLights[i * 3 + 1];
                var radius = packedLights[i * 3 + 2];

                if (radius > 0 && seen.Add(((uint)x << 16) | y))
                    lights.Add(new(x, y, radius));
            }

            return lights;
        }

        return [.. grid.Annotations.StaticLights];
    }

    private byte[] ResolveMifHeader(byte[]? savedMifHeader)
    {
        if (savedMifHeader is { Length: >= DosSaveEngineViewData.MifHeaderBytes })
            return [.. savedMifHeader[..DosSaveEngineViewData.MifHeaderBytes]];

        var hdr = new byte[DosSaveEngineViewData.MifHeaderBytes];
        var mifName = grid.Meta.AreaKind == ArenaAreaKind.Wilderness
            ? "WILD.MIF"
            : session.Geography.Location.ActiveMifName;

        if (content.IsLoaded
            && !WorldSaveLocationMapper.IsProceduralMifName(mifName)
            && content.Archive.TryReadAllBytes(mifName, out var mifBytes)
            && mifBytes.Length >= 6 + DosSaveEngineViewData.MifHeaderBytes)
        {
            mifBytes.AsSpan(6, DosSaveEngineViewData.MifHeaderBytes).CopyTo(hdr);
            return hdr;
        }

        if (grid.Meta.AreaKind is ArenaAreaKind.StartDungeon or ArenaAreaKind.Dungeon or ArenaAreaKind.Interior)
            hdr[0x13] = (byte)Math.Max(1, session.Geography.Place.CurrentFloorLevel + 1);

        return hdr;
    }

    private DosSaveRuntimeMeta BuildRuntimeMeta(byte pileCount, DosActorSlotRecord[] actorSlots)
    {
        var geo = session.Geography;
        var weaponClass = WorldSaveLocationMapper.ComputeWeaponClass(session.Player);
        var climateBand = WorldSaveLocationMapper.ComputeClimateBand(geo.Weather.ClimateCode);
        var songOffset = WorldSaveLocationMapper.ResolveBuildingSongOffset(
            geo.Location.AreaKind,
            geo.Place.BuildingKind,
            session.State.Save.Extras.SavedBuildingSongOffset);
        return new(
            DosSaveRuntimeMeta.DefaultDetailReach,
            DosSaveRuntimeMeta.DefaultVolume,
            DosSaveRuntimeMeta.DefaultVolume,
            weaponClass,
            climateBand,
            songOffset,
            pileCount,
            actorSlots);
    }

    private static ushort[] ClonePlaneWithMargins(ushort[] src, Vec2i mapSize, ushort marginFill)
    {
        var copy = new ushort[LevelVoxelGrid.GridCells];
        src.AsSpan(0, Math.Min(src.Length, copy.Length)).CopyTo(copy);
        VoxelCollisionRules.FillPlaneMargins(copy, mapSize.X, mapSize.Y, marginFill);
        return copy;
    }
}
