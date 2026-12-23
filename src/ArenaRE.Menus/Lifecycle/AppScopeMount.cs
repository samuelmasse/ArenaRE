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
    public void OpenAppState<TState>(Action<TState>? configure)
        where TState : State
    {
        var next = app.New<TState>();
        configure?.Invoke(next);
        rootState.Current = next;
    }

    /// <summary>Instantiates, optionally configures, and activates a world-scoped state when a world is mounted.</summary>
    public void OpenWorldState<TState>(Action<TState>? configure)
        where TState : State
    {
        if (runtime.ActiveWorld == null)
            return;

        var next = runtime.ActiveWorld.New<TState>();
        configure?.Invoke(next);
        rootState.Current = next;
    }

    /// <summary>Instantiates, optionally configures, and activates a level-scoped state when a level is mounted.</summary>
    public void OpenLevelState<TState>(Action<TState>? configure)
        where TState : State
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
