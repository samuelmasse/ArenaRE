namespace ArenaRE;

/// <summary>AlvorBridge action provider for ArenaRE warps, clock/weather overrides, and Classic/Modern renderer controls.</summary>
public class ArenaREBridgeActions(ArenaREBridgeLookup lookup) : IBridgeActionProvider
{
    /// <inheritdoc />
    public void CollectActions(List<BridgeActionInfo> actions)
    {
        actions.Add(new("quick_start", "Create a default hero and enter the Imperial Dungeons (START.MIF)", "Campaign", []));
        actions.Add(new("exit_to_city", "Escape Imperial Dungeons directly into the player's home city", "Campaign", []));
        actions.Add(new("warp_mif", "Warp directly to a .MIF map and optional floor/area kind", "Campaign", [
            new("mif", "string", true, "MIF filename (e.g. START.MIF, IMPPAL.MIF, B_01.MIF)", null),
            new("floor", "int", false, "0-based floor index (default 0)", null),
            new("areaKind", "enum", false, "Optional area kind override", ["Dungeon", "City", "Interior", "Wilderness"]),
        ]));
        actions.Add(new("return_to_title", "Unload active world and return to Title Menu", "Campaign", []));
        actions.Add(new("set_render_mode", "Switch between Modern Vulkan 3D and Classic software renderer", "Renderer", [
            new("mode", "enum", false, "Renderer mode", ["Modern", "Classic"]),
            new("renderScale", "int", false, "Modern 3D internal scale percentage (50..200)", null),
        ]));
        actions.Add(new("set_clock", "Set Tamriel time of day (hour/minute) and refresh outdoor sky lighting", "World", [
            new("hour", "int", true, "Hour of day (0..23)", null),
            new("minute", "int", false, "Minute of hour (0..59, default 0)", null),
        ]));
        actions.Add(new("set_weather", "Override active outdoor weather and fog flags", "World", [
            new("weather", "enum", true, "Weather preset", ["Clear", "Overcast", "DrySnow", "Rain", "HeavySnow"]),
            new("fog", "bool", false, "Enable outdoor fog overlay", null),
        ]));
        actions.Add(new("teleport_tile", "Teleport player to tile (col, row) and optional heading (0..511)", "Level", [
            new("col", "int", true, "Target tile column (X)", null),
            new("row", "int", true, "Target tile row (Y)", null),
            new("heading", "int", false, "Optional compass heading (0..511)", null),
        ]));
    }

    /// <inheritdoc />
    public bool TryInvoke(string name, JsonElement args, out BridgeActionResult result)
    {
        switch (name.ToLowerInvariant())
        {
            case "quick_start": result = RunQuickStart(); return true;
            case "exit_to_city": result = RunExitToCity(); return true;
            case "warp_mif": result = RunWarpMif(args); return true;
            case "return_to_title": result = RunReturnToTitle(); return true;
            case "set_render_mode": result = RunSetRenderMode(args); return true;
            case "set_clock": result = RunSetClock(args); return true;
            case "set_weather": result = RunSetWeather(args); return true;
            case "teleport_tile": result = RunTeleportTile(args); return true;
            default: result = null!; return false;
        }
    }

    private BridgeActionResult RunQuickStart()
    {
        var lifecycle = lookup.FindActiveService<AppScope, AppWorldLifecycle>();

        if (lifecycle == null)
            return new(false, "AppScope is not active.", null);

        lifecycle.QuickStartImperialDungeon();
        return new(true, "Quick-started hero in START.MIF.", null);
    }

    private BridgeActionResult RunExitToCity()
    {
        var lifecycle = lookup.FindActiveService<AppScope, AppWorldLifecycle>();

        if (lifecycle == null || !lifecycle.HasActiveWorld)
            return new(false, "No active world. Run quick_start first.", null);

        lifecycle.ExitStartDungeonToHomeCity(0, false);
        return new(true, "Exited to home city.", null);
    }

    private BridgeActionResult RunWarpMif(JsonElement args)
    {
        var lifecycle = lookup.FindActiveService<AppScope, AppWorldLifecycle>();
        var content = lookup.FindActiveService<AppScope, AppArenaContent>();

        if (lifecycle == null || content == null || !content.IsLoaded)
            return new(false, "Arena content is not loaded.", null);

        var mif = lookup.GetString(args, "mif")?.Trim().ToUpperInvariant();

        if (string.IsNullOrWhiteSpace(mif) || !content.Archive.Contains(mif))
            return new(false, $"MIF '{mif}' not found in archive.", null);

        if (!lifecycle.HasActiveWorld)
            lifecycle.QuickStartImperialDungeon();

        var session = lookup.FindActiveService<WorldScope, WorldSession>();

        if (session == null)
            return new(false, "WorldSession unavailable.", null);

        var floor = lookup.TryGetInt(args, "floor", out var parsedFloor) ? Math.Max(0, parsedFloor) : 0;
        var kindText = lookup.GetString(args, "areaKind");
        var kind = !string.IsNullOrWhiteSpace(kindText) && Enum.TryParse<ArenaAreaKind>(kindText, true, out var parsedKind)
            ? parsedKind
            : ArenaAreaKind.Dungeon;
        var loc = session.Geography.Location;
        loc.ActiveMifName = mif;
        loc.AreaKind = kind;
        session.Geography.Place.CurrentFloorLevel = floor;
        lifecycle.LoadLevel(new(mif, floor, kind, loc.ProvinceIndex, loc.LocationId, loc.LocationSeed));
        return new(true, $"Warped to {mif} (floor {floor}, {kind}).", new { mif, floor, areaKind = kind.ToString() });
    }

    private BridgeActionResult RunReturnToTitle()
    {
        var lifecycle = lookup.FindActiveService<AppScope, AppWorldLifecycle>();

        if (lifecycle == null)
            return new(false, "AppScope is not active.", null);

        lifecycle.ReturnToTitleMenu();
        return new(true, "Returned to Title Menu.", null);
    }

    private BridgeActionResult RunSetRenderMode(JsonElement args)
    {
        var settings = lookup.FindActiveService<AppScope, AppRenderSettings>();

        if (settings == null)
            return new(false, "AppRenderSettings unavailable.", null);

        var modeText = lookup.GetString(args, "mode");

        if (!string.IsNullOrWhiteSpace(modeText) && Enum.TryParse<ArenaRenderMode>(modeText, true, out var mode))
            settings.SetRenderMode(mode, false);

        if (lookup.TryGetInt(args, "renderScale", out var scale))
            settings.RenderScale = Math.Clamp(scale, AppRenderSettings.MinRenderScale, AppRenderSettings.MaxRenderScale);

        return new(true, $"Renderer={settings.RenderMode} scale={settings.RenderScale}%.",
            new { mode = settings.RenderMode.ToString(), renderScale = settings.RenderScale });
    }

    private BridgeActionResult RunSetClock(JsonElement args)
    {
        var session = lookup.FindActiveService<WorldScope, WorldSession>();

        if (session == null)
            return new(false, "No active WorldSession.", null);

        if (!lookup.TryGetInt(args, "hour", out var hour))
            return new(false, "Missing required int parameter 'hour'.", null);

        var minute = lookup.TryGetInt(args, "minute", out var parsedMin) ? Math.Clamp(parsedMin, 0, 59) : 0;
        var clampedHour = Math.Clamp(hour, 0, 23);
        var dayBase = session.Clock.TotalMinutes - (uint)session.Clock.MinuteOfDay;
        session.Clock.SetTotalMinutes(dayBase + (uint)(clampedHour * 60 + minute));
        RefreshSkyAndLight();
        return new(true, $"Clock set to {clampedHour:D2}:{minute:D2}.", new { hour = clampedHour, minute, skyTime = session.Clock.SkyTime });
    }

    private BridgeActionResult RunSetWeather(JsonElement args)
    {
        var session = lookup.FindActiveService<WorldScope, WorldSession>();

        if (session == null)
            return new(false, "No active WorldSession.", null);

        var preset = lookup.GetString(args, "weather")?.Trim().ToLowerInvariant();
        byte code;

        switch (preset)
        {
            case "clear": code = WorldGeography.WeatherClear; break;
            case "overcast": code = WorldGeography.WeatherOvercast; break;
            case "drysnow": code = WorldGeography.WeatherDrySnow; break;
            case "rain": code = WorldGeography.WeatherRain; break;
            case "heavysnow": code = WorldGeography.WeatherHeavySnow; break;
            default: return new(false, $"Unknown weather preset '{preset}'.", null);
        }

        session.Geography.Weather.ActiveWeatherCode = code;

        if (lookup.TryGetBool(args, "fog", out var fog))
            session.Geography.Weather.IsOutdoorFog = fog;

        RefreshSkyAndLight();
        return new(true, $"Weather set to {preset} (0x{code:X2}, fog={session.Geography.Weather.IsOutdoorFog}).",
            new { weather = preset, code, fog = session.Geography.Weather.IsOutdoorFog });
    }

    private BridgeActionResult RunTeleportTile(JsonElement args)
    {
        var motor = lookup.FindActiveService<LevelScope, LevelPlayerMotor>();

        if (motor == null)
            return new(false, "No active level.", null);

        if (!lookup.TryGetInt(args, "col", out var col) || !lookup.TryGetInt(args, "row", out var row))
            return new(false, "Missing required int parameters 'col' and 'row'.", null);

        motor.Position = new((col << 7) + 64, (row << 7) + 64, LevelPlayerMotor.StandingEyeHeight);

        if (lookup.TryGetInt(args, "heading", out var heading))
            motor.Heading = heading & 0x1FF;

        lookup.FindActiveService<LevelScope, LevelModernRenderer>()?.ResetInterpolation();
        return new(true, $"Teleported to tile ({col},{row}), heading={motor.Heading}.",
            new { col, row, heading = motor.Heading });
    }

    private void RefreshSkyAndLight()
    {
        var sky = lookup.FindActiveService<LevelScope, LevelClassicSkyRenderer>();
        var light = lookup.FindActiveService<LevelScope, LevelClassicLightEngine>();
        var fb = lookup.FindActiveService<AppScope, AppFramebuffer>();
        sky?.UpdateOutdoorLight(fb?.Screen);
        light?.UpdateOutdoorLight(fb?.Screen);
        light?.UpdateFrame(fb?.Screen);
    }
}
