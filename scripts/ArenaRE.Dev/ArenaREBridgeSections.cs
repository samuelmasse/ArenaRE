namespace ArenaRE;

/// <summary>Exposes ArenaRE inspection sections for App, World, and Level scopes via AlvorBridge.</summary>
public class ArenaREBridgeSections(ArenaREBridgeLookup lookup) : IBridgeSectionProvider
{
    /// <inheritdoc />
    public void CollectSections(InjectorScope scope, List<BridgeSectionInfo> sections)
    {
        if (scope is AppScope)
        {
            sections.Add(new("renderer", "Renderer & Content", "kv"));
            return;
        }

        if (scope is WorldScope)
        {
            sections.Add(new("session", "World Session", "kv"));
            return;
        }

        if (scope is LevelScope)
        {
            sections.Add(new("level", "Level & Player", "kv"));
            sections.Add(new("lighting", "Lighting & Sky", "kv"));
        }
    }

    /// <inheritdoc />
    public bool TryInspect(InjectorScope scope, long scopeId, string sectionName, out BridgeSectionData data)
    {
        if (scope is AppScope app && IsName(sectionName, "renderer"))
        {
            data = new(scopeId, "renderer", "Renderer & Content", "kv", BuildAppPayload(app));
            return true;
        }

        if (scope is WorldScope world && IsName(sectionName, "session"))
        {
            data = new(scopeId, "session", "World Session", "kv", BuildWorldPayload(world));
            return true;
        }

        if (scope is LevelScope level)
            return TryInspectLevel(level, scopeId, sectionName, out data);

        data = null!;
        return false;
    }

    private bool TryInspectLevel(LevelScope level, long scopeId, string name, out BridgeSectionData data)
    {
        if (IsName(name, "level"))
        {
            data = new(scopeId, "level", "Level & Player", "kv", BuildLevelPayload(level));
            return true;
        }

        if (IsName(name, "lighting"))
        {
            data = new(scopeId, "lighting", "Lighting & Sky", "kv", BuildLightingPayload(level));
            return true;
        }

        data = null!;
        return false;
    }

    private Dictionary<string, object?> BuildAppPayload(AppScope app)
    {
        var instances = app.SnapshotInstances();
        var content = lookup.FindService<AppArenaContent>(instances);
        var settings = lookup.FindService<AppRenderSettings>(instances);
        var audio = lookup.FindService<AppAudio>(instances);
        return new()
        {
            ["RenderMode"] = settings?.RenderMode.ToString() ?? "Unknown",
            ["RenderScale"] = settings?.RenderScale ?? 100,
            ["IsModern"] = settings?.IsModern ?? false,
            ["ContentLoaded"] = content?.IsLoaded ?? false,
            ["GameDirectory"] = content?.GameDirectory ?? string.Empty,
            ["AudioOpen"] = audio?.IsOpen ?? false,
            ["ActiveSong"] = audio?.ActiveSongName ?? string.Empty,
        };
    }

    private Dictionary<string, object?> BuildWorldPayload(WorldScope world)
    {
        var session = lookup.FindService<WorldSession>(world);

        if (session == null)
            return new() { ["Status"] = "No WorldSession" };

        var id = session.Player.Identity;
        var vitals = session.Player.Vitals;
        var loc = session.Geography.Location;
        var clock = session.Clock;
        return new()
        {
            ["PlayerName"] = id.Name,
            ["Level"] = id.Level + 1,
            ["Hp"] = $"{vitals.Hp}/{vitals.MaxHp}",
            ["Stamina"] = $"{vitals.Fatigue}/{vitals.Derived.Tiers.MaxFatigue}",
            ["SpellPoints"] = $"{vitals.Sp}/{vitals.MaxSp}",
            ["Gold"] = session.Player.Status.Gold,
            ["Time"] = $"3E {clock.Year} M{clock.Month + 1} D{clock.Day + 1} {clock.Hour:D2}:{clock.Minute:D2}",
            ["SkyTime"] = clock.SkyTime,
            ["Province"] = session.Geography.GetProvinceName(loc.ProvinceIndex),
            ["Location"] = loc.LocationName,
            ["AreaKind"] = loc.AreaKind.ToString(),
            ["ActiveMif"] = loc.ActiveMifName,
            ["WeatherCode"] = $"0x{session.Geography.Weather.ActiveWeatherCode:X2}",
            ["OutdoorFog"] = session.Geography.Weather.IsOutdoorFog,
            ["RngSeed"] = $"0x{session.Rng.Seed:X8}",
        };
    }

    private Dictionary<string, object?> BuildLevelPayload(LevelScope level)
    {
        var instances = level.SnapshotInstances();
        var grid = lookup.FindService<LevelVoxelGrid>(instances);
        var motor = lookup.FindService<LevelPlayerMotor>(instances);
        var actors = lookup.FindService<LevelActorBag>(instances);
        var flats = lookup.FindService<LevelFlatBag>(instances);
        var projs = lookup.FindService<LevelProjectileBag>(instances);
        var hasDesc = lookup.TryFindValue<LevelDescriptor>(instances, out var desc);
        var modern = lookup.FindService<LevelModernRenderer>(instances);
        return new()
        {
            ["MifName"] = hasDesc ? desc.MifName : string.Empty,
            ["AreaKind"] = grid?.Meta.AreaKind.ToString() ?? "Unknown",
            ["GridSize"] = grid != null ? $"{grid.Meta.MapSize.X}x{grid.Meta.MapSize.Y}" : "0x0",
            ["CeilingHeight"] = grid?.Meta.CeilingHeight ?? 0,
            ["PlayerPos"] = motor != null ? $"({motor.Position.X}, {motor.Position.Y}, z={motor.Position.Z})" : "n/a",
            ["PlayerTile"] = motor != null ? $"({motor.TileX}, {motor.TileY})" : "n/a",
            ["Heading"] = motor?.Heading ?? 0,
            ["WeaponDrawn"] = motor?.IsWeaponDrawn ?? false,
            ["InWater"] = motor?.IsInWater ?? false,
            ["Actors"] = actors?.Ents.Length ?? 0,
            ["Flats"] = flats?.Ents.Length ?? 0,
            ["Projectiles"] = projs?.Ents.Length ?? 0,
            ["ModernCanRender"] = modern?.CanRender ?? false,
        };
    }

    private Dictionary<string, object?> BuildLightingPayload(LevelScope level)
    {
        var instances = level.SnapshotInstances();
        var light = lookup.FindService<LevelClassicLightEngine>(instances);
        var sky = lookup.FindService<LevelSkyState>(instances);

        if (light == null)
            return new() { ["Status"] = "No LevelClassicLightEngine" };

        return new()
        {
            ["IsOutdoor"] = light.IsOutdoor,
            ["IsWilderness"] = light.IsWilderness,
            ["IsFullDaylight"] = light.IsFullDaylight,
            ["IsFogActive"] = light.IsFogActive,
            ["IsFogOverlayActive"] = light.IsFogOverlayActive,
            ["SkyLightLevel"] = light.SkyLightLevel,
            ["AmbientLight88"] = light.AmbientLightLevel88,
            ["LightRowLimit"] = light.LightRowLimit,
            ["LightRowDark"] = light.LightRowDark,
            ["PlayerLightRadius"] = light.PlayerLightRadius,
            ["LevelLights"] = light.LevelLights.Length,
            ["NearLights"] = light.NearLights.Length,
            ["DynamicLights"] = light.DynamicLights.Length,
            ["SkyAssetsLoaded"] = sky != null,
        };
    }

    private static bool IsName(string actual, string expected) =>
        string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
}
