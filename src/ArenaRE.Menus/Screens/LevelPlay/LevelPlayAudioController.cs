namespace ArenaRE;

/// <summary>Drains spatial level sound events and updates area/arrival music playback during 3D gameplay.</summary>
[Level]
public class LevelPlayAudioController(
    AppAudio audio,
    AppRenderSettings renderSettings,
    AppWorldLifecycle lifecycle,
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelSoundQueue sounds)
{
    private readonly List<LevelSoundEvent> drainedSounds = [];

    /// <summary>Synchronizes the audio detail level from the active 3D raycaster detail rings.</summary>
    public void SyncDetailLevel(int detailRings)
    {
        var pct = Math.Clamp((detailRings - LevelClassic3DRenderer.MinDetailRings) * 5, 10, 100);
        audio.SetDetailLevel(pct);
    }

    /// <summary>Drains and discards any pending queued sounds on state entry.</summary>
    public void DrainAndDiscardSounds()
    {
        drainedSounds.Clear();
        sounds.Drain(drainedSounds);
        drainedSounds.Clear();
    }

    /// <summary>Plays all queued level sound effects using Classic mono DOS attenuation or Modern spatial stereo mixing.</summary>
    public void DrainLevelSounds()
    {
        drainedSounds.Clear();
        sounds.Drain(drainedSounds);

        if (drainedSounds.Count == 0)
            return;

        var isModern = renderSettings.IsModernUiActive;
        var listenerPos = sim.Motor.Position;
        var forward = sim.Motor.GetForwardVector();

        for (var i = 0; i < drainedSounds.Count; i++)
        {
            var ev = drainedSounds[i];

            if (!isModern)
            {
                var classicVol = ev.IsSpatial
                    ? (LevelSoundRules.ComputeDosSoundVolume((ushort)ev.DosTilePos, ev.EnqueuedListenerTilePos, 100) ?? 0)
                        / (float)LevelSoundRules.MaxAttenuation
                    : 1f;
                audio.PlaySfx(ev.VocName, classicVol, 0f, ev.DosSoundId, ev.DosTilePos);
                continue;
            }

            var isFootstep = LevelSoundRules.IsFootstepSoundId(ev.DosSoundId);
            var modernScale = isFootstep ? LevelSoundRules.ModernFootstepVolumeScale : 1f;

            if (!ev.IsSpatial || isFootstep)
            {
                audio.PlaySfx(ev.VocName, modernScale, 0f, ev.DosSoundId, ev.DosTilePos);
                continue;
            }

            var (vol, pan) = LevelSoundRules.ComputeSpatialMix(listenerPos, forward, ev.WorldPosition, modernScale);

            if (vol > 0.005f)
                audio.PlaySfx(ev.VocName, vol, pan, ev.DosSoundId, ev.DosTilePos);
        }
    }

    /// <summary>Starts or stops arrival music on level load, optionally deferring classic town jingles until palette upload.</summary>
    public bool PlayArrivalMusic(bool wasJustLoadedFromSave, bool deferClassicTownJingle)
    {
        var isModern = renderSettings.IsModernUiActive;
        var areaKind = sim.Grid.Meta.AreaKind;

        if (areaKind is ArenaAreaKind.City or ArenaAreaKind.Wilderness)
            audio.ClearCombatMusicHold();

        if (areaKind == ArenaAreaKind.City && !sim.Motor.IsInWater && !wasJustLoadedFromSave)
        {
            if (!isModern)
            {
                audio.StopMusic();

                if (deferClassicTownJingle)
                    return true;
            }

            PlayTownArrivalJingle();
            return false;
        }

        if (areaKind == ArenaAreaKind.Interior)
        {
            if (isModern || wasJustLoadedFromSave)
                UpdateDynamicMusic();
            else audio.StopMusic();

            return false;
        }

        if (areaKind is ArenaAreaKind.StartDungeon or ArenaAreaKind.Dungeon)
        {
            if (isModern)
                UpdateDynamicMusic();
            else if (!wasJustLoadedFromSave || !string.IsNullOrEmpty(audio.ActiveSongName))
                audio.StopMusic();

            return false;
        }

        if (!isModern && (wasJustLoadedFromSave || areaKind == ArenaAreaKind.Wilderness))
            audio.StopMusic();
        else UpdateDynamicMusic();

        return false;
    }

    /// <summary>Starts or stops arrival music on level load according to area kind and save-restore flags.</summary>
    public void PlayArrivalMusic(bool wasJustLoadedFromSave) => PlayArrivalMusic(wasJustLoadedFromSave, false);

    /// <summary>Plays the settlement arrival jingle for the current city, town, or village.</summary>
    public void PlayTownArrivalJingle() => audio.PlayTownArrivalJingle(
        session.Geography.Location.LocationKind,
        AppAudio.IsDesertClimateTerrain(session.Geography.Weather.ClimateCode),
        fadeOutPrevious: renderSettings.IsModernUiActive);

    /// <summary>Updates the active area XMI track for the current tick.</summary>
    public void UpdateDynamicMusic() => UpdateDynamicMusic(null, null);

    /// <summary>Updates the active area XMI track using optional pre-clock sky time and weather overrides.</summary>
    public void UpdateDynamicMusic(int? skyTimeOverride, byte? weatherCodeOverride)
    {
        var areaKind = sim.Grid.Meta.AreaKind;
        var isOutdoor = areaKind is ArenaAreaKind.City or ArenaAreaKind.Wilderness;
        audio.ClearCombatMusicHold();

        if (isOutdoor && audio.IsTownArrivalSongActive && !sim.Motor.IsInWater)
            return;

        var targetTrack = ResolveAreaMusicTrack(skyTimeOverride, weatherCodeOverride);

        if (!renderSettings.IsModernUiActive
            && areaKind is ArenaAreaKind.StartDungeon or ArenaAreaKind.Dungeon
            && IsDungeonMusicTrack(audio.ActiveSongName)
            && IsDungeonMusicTrack(targetTrack))
        {
            return;
        }

        audio.PlayMusicWithHold(targetTrack, fadeOut: renderSettings.IsModernUiActive);
    }

    private static bool IsDungeonMusicTrack(string? trackName) =>
        trackName is { Length: 12 }
        && trackName.StartsWith("DUNGEON", StringComparison.OrdinalIgnoreCase)
        && trackName[7] is >= '1' and <= '5'
        && trackName.EndsWith(".XMI", StringComparison.OrdinalIgnoreCase);

    private string ResolveAreaMusicTrack(int? skyTimeOverride, byte? weatherCodeOverride)
    {
        var areaKind = sim.Grid.Meta.AreaKind;

        if (areaKind is ArenaAreaKind.StartDungeon or ArenaAreaKind.Dungeon
            && !string.IsNullOrEmpty(sim.Simulation.ActiveDungeonXmiTrack))
        {
            return sim.Simulation.ActiveDungeonXmiTrack;
        }

        var geo = session.Geography;
        var activeWeatherCode = weatherCodeOverride ?? geo.Weather.ActiveWeatherCode;
        var activeSkyTime = skyTimeOverride ?? session.Clock.SkyTime;
        var ctx = new ArenaMusicContext(
            new ArenaMusicLocation(
                (int)areaKind,
                geo.Place.BuildingKind,
                geo.Location.LocationKind,
                geo.Place.CurrentFloorLevel,
                activeWeatherCode,
                lifecycle.ActiveInteriorMusicTrack),
            new ArenaMusicFlags(
                false,
                sim.Motor.IsInWater,
                geo.Place.IsBrokenIn,
                AppAudio.IsNightSkyTime(activeSkyTime),
                AppAudio.IsDesertClimateTerrain(geo.Weather.ClimateCode),
                false,
                audio.IsFmDriverActive),
            Math.Abs(geo.Location.LocationId + geo.Place.CurrentFloorLevel));
        return audio.SelectAreaMusicTrack(ctx);
    }
}
