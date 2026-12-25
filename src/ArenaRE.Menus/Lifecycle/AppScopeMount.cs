namespace ArenaRE;

/// <summary>Owns creation, loader/unloader execution, and disposal of <see cref="WorldScope"/> and <see cref="LevelScope"/>.</summary>
[App]
public class AppScopeMount(
    RootState rootState,
    InjectorScopeGraph scopes,
    AppScope app,
    AppArenaContent content)
{
    private AppLifecycleRuntimeState runtime;

    /// <summary>Gets the currently mounted playthrough <see cref="WorldScope"/>, if one is active.</summary>
    public WorldScope? ActiveWorld => runtime.ActiveWorld;

    /// <summary>Gets the currently mounted <see cref="LevelScope"/>, if one is active.</summary>
    public LevelScope? ActiveLevel => runtime.ActiveLevel;

    /// <summary>Gets whether a live playthrough world is currently mounted.</summary>
    public bool HasActiveWorld => runtime.ActiveWorld != null;

    /// <summary>Gets the rolled interior XMI music track for the mounted 3D building interior, or empty.</summary>
    public string ActiveInteriorMusicTrack => runtime.ActiveInteriorMusicTrack ?? string.Empty;

    /// <summary>Gets the currently active root state.</summary>
    public State CurrentState => rootState.Current;

    /// <summary>Gets whether an application scope is attached for creating app-level states.</summary>
    public bool HasAppScope => app != null;

    /// <summary>Gets whether an injector scope graph is attached for creating child scopes.</summary>
    public bool HasScopeGraph => scopes != null;

    /// <summary>Builds a <see cref="LevelDescriptor"/> from the active <see cref="WorldGeography"/> state.</summary>
    public static LevelDescriptor BuildDescriptor(WorldGeography geo) => new(
        geo.Location.ActiveMifName,
        geo.Place.CurrentFloorLevel,
        geo.Location.AreaKind,
        geo.Location.ProvinceIndex,
        geo.Location.LocationId,
        geo.Location.LocationSeed);

    /// <summary>Updates the active interior music track name.</summary>
    public void SetInteriorMusicTrack(string track) => runtime.ActiveInteriorMusicTrack = track;

    /// <summary>Instantiates, optionally configures, and activates an application-scoped state.</summary>
    public void OpenAppState<TState>(Action<TState>? configure) where TState : State
    {
        var next = app.New<TState>();
        configure?.Invoke(next);
        rootState.Current = next;
    }

    /// <summary>Instantiates, optionally configures, and activates a world-scoped state when a world is mounted.</summary>
    public void OpenWorldState<TState>(Action<TState>? configure) where TState : State
    {
        if (runtime.ActiveWorld == null)
            return;

        var next = runtime.ActiveWorld.New<TState>();
        configure?.Invoke(next);
        rootState.Current = next;
    }

    /// <summary>Instantiates, optionally configures, and activates a level-scoped state when a level is mounted.</summary>
    public void OpenLevelState<TState>(Action<TState>? configure) where TState : State
    {
        if (runtime.ActiveLevel == null)
            return;

        var next = runtime.ActiveLevel.New<TState>();
        configure?.Invoke(next);
        rootState.Current = next;
    }

    /// <summary>Replaces any active world with a newly created and loaded <see cref="WorldScope"/>.</summary>
    public WorldScope CreateWorld(string label)
    {
        UnloadWorld();
        var world = scopes.Scope<WorldScope>(app, label);
        runtime.ActiveWorld = world;
        scopes.Run<WorldLoaderScope>(world, static loader => loader.Get<WorldLoader>().Run());

        if (content.IsLoaded)
            world.Get<WorldSession>().Geography.EnterStartDungeon();

        return world;
    }

    /// <summary>Creates a quick-start world populated with the default hero in the starting dungeon.</summary>
    public WorldSession CreateQuickStartWorld()
    {
        var world = CreateWorld("ArenaRE quick-start world");
        var session = world.Get<WorldSession>();
        var generator = world.Get<WorldCharacterGenerator>();
        var draft = CharacterCreationDraft.Create("Talos Stormcrown", 16, 2, false, 0);
        generator.RollStats(draft);
        generator.FinalizeCharacter(draft, session.Player);
        session.Quests.Slots.SetPlayerFace(session.Player.Identity);
        session.Geography.EnterStartDungeon();
        return session;
    }

    /// <summary>Creates a fresh world and applies <paramref name="snapshot"/> while preserving RNG and ceiling carryover.</summary>
    public WorldSession CreateWorldFromSave(int slotIndex, in DosSaveSnapshot snapshot, bool rollTitleWeather) =>
        CreateWorldFromSave(slotIndex, in snapshot, rollTitleWeather, false);

    /// <summary>Creates a fresh world and applies <paramref name="snapshot"/> with optional classic in-game load carryover.</summary>
    public WorldSession CreateWorldFromSave(
        int slotIndex,
        in DosSaveSnapshot snapshot,
        bool rollTitleWeather,
        bool preserveClassicInGameLoadQuirks)
    {
        var prevSession = runtime.ActiveWorld?.Get<WorldSession>();
        uint? preservedRng = prevSession?.Rng.Seed;
        int? previousCeilingHeight = runtime.ActiveLevel?.Get<LevelVoxelGrid>().Meta.CeilingHeight;
        var prevPeopleActiveCount = runtime.ActiveLevel?.Get<LevelAiState>().Counters.Slots.DosPeopleActiveCount ?? 0;
        int? prevSkyDay = prevSession?.Clock.SkyDay;
        int? prevSkyTime = prevSession?.Clock.SkyTime;
        var world = CreateWorld($"ArenaRE loaded slot {slotIndex:D2}");
        var session = world.Get<WorldSession>();

        if (previousCeilingHeight.HasValue)
            session.State.Carryover.PreviousAreaCeilingHeight = previousCeilingHeight.Value;

        session.State.Carryover.PreviousPeopleActiveCount = prevPeopleActiveCount;

        if (preservedRng.HasValue)
            session.Rng.Seed = preservedRng.Value;

        if (rollTitleWeather)
        {
            session.Geography.RollDailyWeather(session.Rng, 0);
            preservedRng = session.Rng.Seed;
        }

        world.Get<WorldSaveReader>().ApplySave(snapshot);
        session.State.Carryover.PreserveClassicInGameLoadQuirks = preserveClassicInGameLoadQuirks;

        if (preserveClassicInGameLoadQuirks && prevSkyDay.HasValue && prevSkyTime.HasValue)
            session.Clock.SetSkyClock(prevSkyDay.Value, prevSkyTime.Value);

        if (preservedRng.HasValue)
            session.Rng.Seed = preservedRng.Value;

        return session;
    }

    /// <summary>Mounts the <see cref="LevelScope"/> described by <see cref="WorldGeography"/> and enters 3D gameplay.</summary>
    public void EnterActiveLevel()
    {
        if (runtime.ActiveWorld == null)
            return;

        var session = runtime.ActiveWorld.Get<WorldSession>();
        var geo = session.Geography;
        var prevHeading = runtime.ActiveLevel != null
            ? runtime.ActiveLevel.Get<LevelPlayerMotor>().Heading
            : geo.Outdoor.Heading;

        if (runtime.ActiveLevel != null)
            session.State.Carryover.PreviousAreaCeilingHeight = runtime.ActiveLevel.Get<LevelVoxelGrid>().Meta.CeilingHeight;

        if (runtime.ActiveLevel != null && rootState.Current is TravelMapState or VisionState)
            session.State.Carryover.Render.SubscreenRelocatedPlanes = true;

        if (geo.Location.AreaKind != ArenaAreaKind.Interior)
            SetInteriorMusicTrack(string.Empty);

        var preserveHeading = prevHeading >= 0
            && (geo.Location.AreaKind == ArenaAreaKind.City || geo.Location.AreaKind == ArenaAreaKind.Dungeon)
            && geo.Outdoor.Position.X == 0;
        MountLevel(
            BuildDescriptor(geo),
            preserveHeading ? level => level.Get<LevelPlayerMotor>().Heading = prevHeading : null);
    }

    /// <summary>Transitions between multi-level dungeon floors and flips arrival heading 180 degrees.</summary>
    public void EnterFloorTransition(int targetFloor, int previousHeading)
    {
        if (runtime.ActiveWorld == null)
            return;

        runtime.ActiveLevel?.Get<LevelFloorReload>().SaveCurrentLevelStates();
        var session = runtime.ActiveWorld.Get<WorldSession>();
        session.Geography.Place.CurrentFloorLevel = Math.Max(0, targetFloor);
        var arrivalHeading = (previousHeading + 256) & 0x1FF;
        MountLevel(
            BuildDescriptor(session.Geography),
            level => level.Get<LevelPlayerMotor>().Heading = arrivalHeading);
    }

    /// <summary>Leaves a city through a city gate into the surrounding wilderness.</summary>
    public void EnterWildernessFromCity(Vec3i cityPos, int heading, Vec2i gateTile)
    {
        if (runtime.ActiveWorld == null)
            return;

        var session = runtime.ActiveWorld.Get<WorldSession>();
        runtime.ActiveWorld.Get<WorldAreaTransitions>().PrepareWildernessFromCity(cityPos, heading, gateTile);
        SetInteriorMusicTrack(string.Empty);
        MountLevel(BuildDescriptor(session.Geography), null);
    }

    /// <summary>Resumes the currently loaded <see cref="LevelScope"/> without reloading geometry.</summary>
    public void ResumeCurrentLevel()
    {
        if (runtime.ActiveLevel == null)
        {
            EnterActiveLevel();
            return;
        }

        var prev = rootState.Current;

        if (runtime.ActiveWorld != null
            && (prev is CharSheetState or LogbookState or TravelMapState
                || (prev is ShopServiceState shop && shop.Runtime.Flags.VisitedSpellmaker)))
        {
            var grid = runtime.ActiveLevel.Get<LevelVoxelGrid>();
            var clearDungeonFloorRow = prev is CharSheetState sheet && sheet.VisitedEquipmentPage;
            runtime.ActiveWorld.Get<WorldSession>().State.Carryover.Render.MarkSubscreenRelocatedPlanes(
                grid.Meta.AreaKind,
                grid.WallPlane,
                grid.Meta.MapSize,
                clearDungeonFloorRow);
        }

        OpenLevelState<LevelPlayState>(play =>
        {
            play.SkipAreaArrivalMusicOnNextLoad = true;

            if (prev is NpcTalkState or ShopServiceState or LoadSaveState)
                play.SkipFadeInOnNextLoad = true;
            else if (prev is AutomapState or CharSheetState or LogbookState or TravelMapState)
                play.UseSlowFadeInOnNextLoad = true;
        });
    }

    /// <summary>Replaces any active level with a newly loaded <see cref="LevelScope"/> and activates gameplay.</summary>
    public void MountLevel(LevelDescriptor descriptor, Action<LevelScope>? postLoad)
    {
        if (runtime.ActiveWorld == null)
            return;

        runtime.ActiveWorld.Get<WorldAreaTransitions>().ClearAreaLockpickStateIfFresh();
        UnloadLevel();
        var level = scopes.Scope<LevelScope>(runtime.ActiveWorld, $"Level {descriptor.MifName}").With(descriptor);
        runtime.ActiveLevel = level;
        scopes.Run<LevelLoaderScope>(level, static loader =>
        {
            loader.Get<LevelLoader>().Run();
            loader.Get<LevelFrontendLoader>().Run();
        });
        postLoad?.Invoke(level);
        rootState.Current = level.New<LevelPlayState>();
    }

    /// <summary>Unloads the active <see cref="LevelScope"/> cleanly.</summary>
    public void UnloadLevel()
    {
        if (runtime.ActiveLevel == null)
            return;

        var level = runtime.ActiveLevel;
        runtime.ActiveLevel = null;

        if (runtime.ActiveWorld != null)
        {
            level.Get<LevelAutomapPersistence>().PersistCurrentLevel();
            var grid = level.Get<LevelVoxelGrid>();
            var render = runtime.ActiveWorld.Get<WorldSession>().State.Carryover.Render;
            render.CaptureFloorRowCarryover(grid.Meta.AreaKind, grid.WallPlane, grid.Meta.MapSize);
        }

        scopes.Run<LevelLoaderScope>(level, static loader =>
        {
            loader.Get<LevelFrontendUnloader>().Run();
            loader.Get<LevelUnloader>().Run();
        });
        scopes.End(level);
    }

    /// <summary>Unloads the active level and <see cref="WorldScope"/> cleanly.</summary>
    public void UnloadWorld()
    {
        UnloadLevel();
        runtime.ActiveInteriorMusicTrack = string.Empty;

        if (runtime.ActiveWorld == null)
            return;

        var world = runtime.ActiveWorld;
        runtime.ActiveWorld = null;
        scopes.Run<WorldLoaderScope>(world, static loader => loader.Get<WorldUnloader>().Run());
        scopes.End(world);
    }
}
