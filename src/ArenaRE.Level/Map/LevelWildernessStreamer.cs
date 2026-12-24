namespace ArenaRE;

/// <summary>Generates the 64x64 wilderness grid and streams its 2x2 sliding .RMD quadrant window as the player moves.</summary>
[Level]
public class LevelWildernessStreamer(
    Log log,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    WildernessWindowState window,
    LevelCityLocationBuilder locBuilder,
    LevelWildernessWindowLoader windowLoader,
    LevelCityTownsfolkSpawner townsfolkSpawner)
{
    private const int WildCenterLowBound = 0x1000;
    private const int WildCenterHighBound = 0x3000;
    private const int DayStartSkyTime = 0x0110;
    private const int DayEndSkyTime = 0x02F0;
    private const ushort MapFlagOutdoors = 0b0000_0000_0000_0100;
    private const ushort MapFlagFullDaylight = 0b1000_0000_0000_0000;
    private const ushort LevelFlagWilderness = 0b0000_0010_0000_0000;
    private const ushort LevelFlagWildReturn = 0b0010_0000_0000_0000;
    private const ushort GameFlagDayActive = 0b0000_0010_0000_0000;
    private const ushort GameFlagNightActive = 0b0000_0100_0000_0000;

    /// <summary>Gets the mutable 64x64 wilderness grid and 2x2 sliding window tracking state.</summary>
    public WildernessWindowState Window => window;

    /// <summary>Generates the 64x64 wilderness grid, loads the active 2x2 .RMD window, and places the player.</summary>
    public bool GenerateWilderness(int provinceIndex, int locationId)
    {
        var loc = locBuilder.BuildCityLocation(provinceIndex, locationId);
        locBuilder.ApplyLocationToGeography(loc, ArenaAreaKind.Wilderness);
        session.Geography.ApplyOutdoorWeather(session.Rng, session.Clock.SkyDay);

        var returning = (session.State.Save.Meta.SavedLevelFlags & LevelFlagWildReturn) != 0
            && session.State.Flags.WildSeed != 0;
        windowLoader.PopulateWildernessGrid(returning);

        session.Geography.ApplyOutdoorWeather(session.Rng, session.Clock.SkyDay);
        session.Geography.Weather.ConsumePreLevelWeatherDropInitRng(session.Rng);
        var infName = locBuilder.SelectOutdoorInfName(true, loc.Coords.ClimateCode, session.Geography.Weather.ActiveWeatherCode);
        var inf = locBuilder.LoadInfDescriptor(infName);

        grid.Reset(new(LevelVoxelGrid.GridDim, LevelVoxelGrid.GridDim), ArenaAreaKind.Wilderness, inf);
        session.State.Carryover.Render.ResetScratchArmorWindowToDefaultTable();
        ResolveInitialWildSpawn(returning, out var spawnPos, out var spawnHeading, out var nudgedFromGate);
        UpdateWildernessSaveState(infName);

        window.LoadedWindowBlocks.AsSpan().Fill(0xFF);
        windowLoader.LoadFullWildernessWindow();
        spawnPos = AdjustBlockedWildSpawn(spawnPos, nudgedFromGate);

        motor.Place(spawnPos, spawnHeading);
        townsfolkSpawner.SpawnWildernessTownsfolk(window);
        window.LastWildPos = new(motor.Position.X, motor.Position.Y);
        window.HasLastWildPos = true;
        grid.RevealAutomapAround(motor.TileX, motor.TileY, session.Content);
        log.Info(
            $"Generated wilderness outside '{session.Geography.Location.LocationName}' " +
            $"(origin={window.Origin}, INF={infName}, climate={loc.Coords.ClimateCode}).");
        return true;
    }

    /// <summary>Spawns daytime wilderness townsfolk for the player's current inhabited block after an in-game load.</summary>
    public void SpawnSavedWildernessTownsfolk() => townsfolkSpawner.SpawnWildernessTownsfolk(window);

    /// <summary>Rebuilds the 64x64 wilderness block grid and 2x2 sliding window metadata for a loaded wilderness save.</summary>
    public void RestoreSavedWildernessContext(Vec3i playerPos)
    {
        windowLoader.PopulateWildernessGrid(session.State.Flags.WildSeed != 0);
        window.Origin = WildernessBlockRules.ClampWildOrigin(session.Geography.Outdoor.WildBlockOrigin);
        session.Geography.Outdoor.WildBlockOrigin = window.Origin;

        for (var qy = 0; qy < 2; qy++)
        {
            for (var qx = 0; qx < 2; qx++)
                window.LoadedWindowBlocks[(qy << 1) | qx] = window.WildGrid[((window.Origin.Y + qy) << 6) | (window.Origin.X + qx)];
        }

        window.LastWildPos = new(playerPos.X, playerPos.Y);
        window.HasLastWildPos = true;
    }

    /// <summary>Updates the 2x2 sliding wilderness window whenever the player crosses a 64-tile quadrant boundary.</summary>
    public void CheckWildernessWindowShift(bool isWildArea)
    {
        if ((!isWildArea && grid.Meta.AreaKind != ArenaAreaKind.Wilderness) || window.IsFrozen)
            return;

        var pos = motor.Position;

        if (!window.HasLastWildPos)
        {
            window.LastWildPos = new(WildernessBlockRules.WildBlockStepUnits, WildernessBlockRules.WildBlockStepUnits);
            window.HasLastWildPos = true;
        }

        ComputeWindowAxisShift(pos, out var px, out var py, out var nextOrigin, out var shiftX, out var shiftY);
        window.LastWildPos = new(px, py);

        if (shiftX == 0 && shiftY == 0)
            return;

        var tileDx = shiftX >> 7;
        var tileDy = shiftY >> 7;
        var oldOrigin = window.Origin;
        window.Origin = nextOrigin;
        session.Geography.Outdoor.WildBlockOrigin = nextOrigin;

        windowLoader.ApplyWindowShift(oldOrigin, nextOrigin, shiftX, shiftY, tileDx, tileDy);
        motor.Position = new(px, py, pos.Z);

        if (session.Clock.SkyTime < DayStartSkyTime || session.Clock.SkyTime > DayEndSkyTime)
            motor.ResetWalkAcceleration();

        grid.RevealAutomapAround(motor.TileX, motor.TileY, session.Content);
    }

    /// <summary>Saves the current wilderness player pose and window origin so returning from interiors restores them.</summary>
    public void SaveWildernessState()
    {
        session.Geography.Outdoor.Position = motor.Position;
        session.Geography.Outdoor.Heading = motor.Heading;
        session.Geography.Outdoor.AreaKind = ArenaAreaKind.Wilderness;
        session.Geography.Outdoor.WildBlockOrigin = window.Origin;
        session.State.Save.Meta.SavedLevelFlags |= LevelFlagWildReturn;
    }

    /// <summary>Scans the 64x64 wilderness grid for the nearest block matching any ID in <paramref name="targetBlockIds"/>.</summary>
    public WildernessNearestBlockResult FindNearestWildernessBlock(ReadOnlySpan<byte> targetBlockIds)
    {
        var globalBlock = new Vec2i((motor.Position.X >> 13) + window.Origin.X, (motor.Position.Y >> 13) + window.Origin.Y);
        return WildernessBlockRules.FindNearestWildernessBlock(window.WildGrid, globalBlock, targetBlockIds);
    }

    private void ResolveInitialWildSpawn(bool returning, out Vec3i spawnPos, out int spawnHeading, out bool nudgedFromGate)
    {
        nudgedFromGate = false;

        if (returning)
        {
            session.State.Save.Meta.SavedLevelFlags = (ushort)(session.State.Save.Meta.SavedLevelFlags & ~LevelFlagWildReturn);
            session.Geography.Outdoor.HasGateNudge = false;
            window.Origin = WildernessBlockRules.ClampWildOrigin(session.Geography.Outdoor.WildBlockOrigin);
            var savedPos = session.Geography.Outdoor.Position;
            var z = savedPos.Z > 0 ? savedPos.Z : LevelPlayerMotor.StandingEyeHeight;
            spawnPos = WildernessBlockRules.ClampWildSpawnPosition(savedPos.X, savedPos.Y, z);
            spawnHeading = session.Geography.Outdoor.Heading;
            return;
        }

        window.Origin = new(WorldGeography.DefaultWildOrigin, WorldGeography.DefaultWildOrigin);
        var rawOutside = session.Geography.Outdoor.Position;

        if (rawOutside.X <= 0 && rawOutside.Y <= 0)
        {
            spawnPos = default;
            spawnHeading = 256;
            return;
        }

        RecenterInitialSpawn(rawOutside, out var pos2D, out var nextOrigin);

        if (session.Geography.Outdoor.HasGateNudge)
        {
            session.Geography.Outdoor.HasGateNudge = false;
            pos2D = WildernessBlockRules.NudgeWildernessGateSpawn(
                pos2D,
                new(rawOutside.X, rawOutside.Y),
                session.Geography.Outdoor.GateTile);
            nudgedFromGate = true;
        }

        window.Origin = WildernessBlockRules.ClampWildOrigin(nextOrigin);
        spawnPos = WildernessBlockRules.ClampWildSpawnPosition(pos2D.X, pos2D.Y, LevelPlayerMotor.StandingEyeHeight);
        spawnHeading = session.Geography.Outdoor.Heading;
    }

    private void RecenterInitialSpawn(Vec3i rawOutside, out Vec2i pos, out Vec2i nextOrigin)
    {
        var px = rawOutside.X;
        var py = rawOutside.Y;
        var ox = window.Origin.X;
        var oy = window.Origin.Y;
        const int Step = WildernessBlockRules.WildBlockStepUnits;
        const int MaxOrigin = WildernessBlockRules.WildGridDim - 2;

        if (px < WildCenterLowBound && ox > 0) { px += Step; ox--; }
        if (px > WildCenterHighBound && ox < MaxOrigin) { px -= Step; ox++; }
        if (py < WildCenterLowBound && oy > 0) { py += Step; oy--; }
        if (py > WildCenterHighBound && oy < MaxOrigin) { py -= Step; oy++; }

        pos = new(px, py);
        nextOrigin = new(ox, oy);
    }

    private void UpdateWildernessSaveState(string infName)
    {
        session.Geography.Outdoor.WildBlockOrigin = window.Origin;
        var meta = session.State.Save.Meta;
        meta.SavedInfName = infName;
        meta.SavedMapSize = new(LevelVoxelGrid.GridDim, LevelVoxelGrid.GridDim);
        meta.SavedMapFlags = MapFlagOutdoors | MapFlagFullDaylight;
        meta.SavedLevelFlags = (ushort)((meta.SavedLevelFlags & ~LevelFlagWildReturn) | LevelFlagWilderness);
        session.State.Flags.GameFlags = (ushort)(session.State.Flags.GameFlags & ~(GameFlagDayActive | GameFlagNightActive));
    }

    private Vec3i AdjustBlockedWildSpawn(Vec3i spawnPos, bool nudgedFromGate)
    {
        if (spawnPos.X == 0 && spawnPos.Y == 0)
        {
            var open = FindOpenTileNear(64, 64);
            return new(open.X * 128 + 64, open.Y * 128 + 64, LevelPlayerMotor.StandingEyeHeight);
        }

        if (!nudgedFromGate && grid.IsTileBlocked(spawnPos.X >> 7, spawnPos.Y >> 7, 0))
        {
            var open = FindOpenTileNear(spawnPos.X >> 7, spawnPos.Y >> 7);
            return new(open.X * 128 + 64, open.Y * 128 + 64, spawnPos.Z);
        }

        return spawnPos;
    }

    private void ComputeWindowAxisShift(
        Vec3i pos,
        out int px,
        out int py,
        out Vec2i nextOrigin,
        out int shiftX,
        out int shiftY)
    {
        px = pos.X;
        py = pos.Y;
        var ox = window.Origin.X;
        var oy = window.Origin.Y;
        shiftX = 0;
        shiftY = 0;

        const int Step = WildernessBlockRules.WildBlockStepUnits;
        const int MaxOrigin = WildernessBlockRules.WildGridDim - 2;

        if ((px >> 12) != (window.LastWildPos.X >> 12))
        {
            if ((px >> 12) == 0 && ox > 0) { shiftX = Step; px += Step; ox--; }
            else if ((px >> 12) >= 3 && ox < MaxOrigin) { shiftX = -Step; px -= Step; ox++; }
        }

        if ((py >> 12) != (window.LastWildPos.Y >> 12))
        {
            if ((py >> 12) == 0 && oy > 0) { shiftY = Step; py += Step; oy--; }
            else if ((py >> 12) >= 3 && oy < MaxOrigin) { shiftY = -Step; py -= Step; oy++; }
        }

        nextOrigin = new(ox, oy);
    }

    private Vec2i FindOpenTileNear(int cx, int cy)
    {
        for (var r = 0; r <= 12; r++)
        {
            for (var dy = -r; dy <= r; dy++)
            {
                for (var dx = -r; dx <= r; dx++)
                {
                    var tx = Math.Clamp(cx + dx, 2, 125);
                    var ty = Math.Clamp(cy + dy, 2, 125);

                    if (!grid.IsTileBlocked(tx, ty, 0) && grid.GetChasmKind(tx, ty) == 0)
                        return new(tx, ty);
                }
            }
        }

        return new(cx, cy);
    }
}
