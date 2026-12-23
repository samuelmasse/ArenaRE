namespace ArenaRE;

/// <summary>Coordinates playthrough world/level transitions and classic screen navigation.</summary>
[App]
public class AppWorldLifecycle(
    Log log,
    AppAudio audio,
    AppSaveCatalog saveCatalog,
    AppScopeMount mount,
    AppScreenHandoffState handoff)
{
    private bool hasRunTitleGameSetup;
    private bool pendingTitleLoadGameSetup;

    /// <summary>Gets the shared cross-screen framebuffer and cursor handoff state.</summary>
    public AppScreenHandoffState Handoff => handoff;

    /// <summary>Gets the currently active playthrough <see cref="WorldScope"/>, if one is loaded.</summary>
    public WorldScope? ActiveWorld => mount.ActiveWorld;

    /// <summary>Gets the currently active <see cref="LevelScope"/>, if one is loaded.</summary>
    public LevelScope? ActiveLevel => mount.ActiveLevel;

    /// <summary>Gets whether a live playthrough world is currently mounted.</summary>
    public bool HasActiveWorld => mount.HasActiveWorld;

    /// <summary>Gets the rolled interior XMI music track for the mounted 3D building interior, or empty if outdoor/dungeon.</summary>
    public string ActiveInteriorMusicTrack => mount.ActiveInteriorMusicTrack;

    /// <summary>Gets the current dungeon floor's rolled XMI music track, or empty when not in a dungeon.</summary>
    public virtual string ActiveDungeonMusicTrack => mount.ActiveLevel?.Get<LevelSimulation>()?.ActiveDungeonXmiTrack ?? string.Empty;

    /// <summary>Stops active music immediately before loading a saved game slot.</summary>
    public void StopMusicForSaveLoad() => audio.StopMusic();

    /// <summary>Opens the guided missing-files setup screen.</summary>
    public void OpenMissingGameFiles() => mount.OpenAppState<MissingGameFilesState>(null);

    /// <summary>Opens the classic Arena Title Menu screen.</summary>
    public void OpenTitleMenu() => mount.OpenAppState<TitleMenuState>(null);

    /// <summary>Opens the classic CD-ROM intro sequence.</summary>
    public void OpenIntroSequence() => mount.OpenAppState<IntroSequenceState>(null);

    /// <summary>Unloads any active level and world and returns to the Title Menu.</summary>
    public virtual void ReturnToTitleMenu()
    {
        mount.UnloadWorld();

        if (mount.HasAppScope)
            mount.OpenAppState<TitleMenuState>(null);
    }

    /// <summary>Unloads any active level and world and replays the classic intro sequence before the Title Menu.</summary>
    public virtual void ReturnToTitleIntro()
    {
        mount.UnloadWorld();

        if (mount.HasAppScope)
            mount.OpenAppState<IntroSequenceState>(intro => intro.Configure(true));
    }

    /// <summary>Opens the Load Game screen from the Title Menu or an active session.</summary>
    public virtual void OpenLoadScreen(bool returnToTitle)
    {
        MarkTitleLoadEntered(returnToTitle);
        mount.OpenAppState<LoadSaveState>(screen => screen.Configure(LoadSaveMode.Load, returnToTitle));
    }

    /// <summary>Opens the Save Game screen wired to snapshot the active level and return to it.</summary>
    public virtual void OpenSaveScreen(Func<int, string, bool> saveAction, Action returnAction) =>
        OpenLoadSaveScreen(LoadSaveMode.Save, saveAction, returnAction);

    /// <summary>Opens the Load/Save screen in <paramref name="initialMode"/> with live saving enabled.</summary>
    public virtual void OpenLoadSaveScreen(
        LoadSaveMode initialMode,
        Func<int, string, bool> saveAction,
        Action returnAction)
    {
        if (!mount.HasActiveWorld)
            return;

        mount.OpenAppState<LoadSaveState>(screen =>
        {
            screen.Configure(initialMode, false);
            screen.ConfigureSaveAction(saveAction, returnAction);
        });
    }

    /// <summary>Creates a fresh <see cref="WorldScope"/> and opens the Character Creation wizard.</summary>
    public void StartCharacterCreation()
    {
        if (!mount.HasScopeGraph)
            return;

        mount.CreateWorld("ArenaRE new game world");
        mount.OpenWorldState<CharCreationState>(null);
    }

    /// <summary>Creates a default Hero immediately and enters the Imperial Dungeon for fast testing.</summary>
    public void QuickStartImperialDungeon()
    {
        var world = mount.CreateWorld("ArenaRE quick-start world");
        var session = world.Get<WorldSession>();
        var generator = world.Get<WorldCharacterGenerator>();
        var draft = CharacterCreationDraft.Create("Talos Stormcrown", 16, 2, false, 0);
        generator.RollStats(draft);
        generator.FinalizeCharacter(draft, session.Player);
        session.Quests.Slots.SetPlayerFace(session.Player.Identity);
        session.Geography.EnterStartDungeon();
        var identity = session.Player.Identity;
        log.Info($"Quick-started '{identity.Name}' (Lv.{identity.Level + 1}) in {session.Geography.Location.ActiveMifName}.");
        EnterActiveLevel();
    }

    /// <summary>Transitions from character creation into Ria Silmane's intro vision.</summary>
    public void EnterIntroVision() => mount.OpenWorldState<VisionState>(null);

    /// <summary>Loads the <see cref="LevelScope"/> described by <see cref="WorldGeography"/> and enters 3D gameplay.</summary>
    public virtual void EnterActiveLevel()
    {
        if (mount.ActiveWorld == null)
            return;

        var session = mount.ActiveWorld.Get<WorldSession>();
        var geo = session.Geography;
        var prevHeading = mount.ActiveLevel != null
            ? mount.ActiveLevel.Get<LevelPlayerMotor>().Heading
            : geo.Outdoor.Heading;

        if (mount.ActiveLevel != null)
            session.State.Carryover.PreviousAreaCeilingHeight = mount.ActiveLevel.Get<LevelVoxelGrid>().Meta.CeilingHeight;

        if (mount.ActiveLevel != null && mount.CurrentState is TravelMapState or VisionState)
            session.State.Carryover.Render.SubscreenRelocatedPlanes = true;

        if (geo.Location.AreaKind != ArenaAreaKind.Interior)
            mount.SetInteriorMusicTrack(string.Empty);

        var preserveHeading = prevHeading >= 0
            && (geo.Location.AreaKind == ArenaAreaKind.City || geo.Location.AreaKind == ArenaAreaKind.Dungeon)
            && geo.Outdoor.Position.X == 0;
        mount.MountLevel(
            AppScopeMount.BuildDescriptor(geo),
            preserveHeading ? level => level.Get<LevelPlayerMotor>().Heading = prevHeading : null);
    }

    /// <summary>Loads a specific <see cref="LevelDescriptor"/> inside the active <see cref="WorldScope"/>.</summary>
    public void LoadLevel(LevelDescriptor descriptor) => mount.MountLevel(descriptor, null);

    /// <summary>Transitions between multi-level dungeon floors and flips arrival heading 180 degrees.</summary>
    public virtual void EnterFloorTransition(int targetFloor, int previousHeading)
    {
        if (mount.ActiveWorld == null)
            return;

        mount.ActiveLevel?.Get<LevelFloorReload>().SaveCurrentLevelStates();
        var session = mount.ActiveWorld.Get<WorldSession>();
        session.Geography.Place.CurrentFloorLevel = Math.Max(0, targetFloor);
        var arrivalHeading = (previousHeading + 256) & 0x1FF;
        mount.MountLevel(
            AppScopeMount.BuildDescriptor(session.Geography),
            level => level.Get<LevelPlayerMotor>().Heading = arrivalHeading);
    }

    /// <summary>Escapes the starting dungeon into the player's Tamriel home settlement.</summary>
    public virtual void ExitStartDungeonToHomeCity(int exitHeading, bool weaponDrawn)
    {
        if (mount.ActiveWorld == null)
            return;

        var session = mount.ActiveWorld.Get<WorldSession>();
        mount.ActiveWorld.Get<WorldAreaTransitions>().PrepareHomeCityExit();
        mount.SetInteriorMusicTrack(string.Empty);
        var loc = session.Geography.Location;
        log.Info($"Escaped Imperial Dungeons to '{loc.LocationName}' (prov={loc.ProvinceIndex}, mif={loc.ActiveMifName}).");

        mount.MountLevel(AppScopeMount.BuildDescriptor(session.Geography), level =>
        {
            var motor = level.Get<LevelPlayerMotor>();

            if (exitHeading >= 0)
                motor.Heading = exitHeading;

            motor.IsWeaponDrawn = weaponDrawn;
        });
    }

    /// <summary>Loads a 3D building interior while preserving saved outdoor coordinates in <see cref="WorldGeography"/>.</summary>
    public virtual void EnterBuildingInterior(string interiorMif, int buildingKind, int buildingIndex, string musicTrack, bool isBreakIn)
    {
        if (mount.ActiveWorld == null || string.IsNullOrWhiteSpace(interiorMif))
            return;

        var session = mount.ActiveWorld.Get<WorldSession>();

        if (mount.ActiveLevel != null)
            session.State.Carryover.PreviousAreaCeilingHeight = mount.ActiveLevel.Get<LevelVoxelGrid>().Meta.CeilingHeight;

        mount.ActiveWorld.Get<WorldAreaTransitions>().PrepareBuildingInterior(interiorMif, buildingKind, buildingIndex, isBreakIn);
        mount.SetInteriorMusicTrack(musicTrack);
        log.Info($"Entering 3D interior '{interiorMif}' (kind={buildingKind}, bld={buildingIndex}, breakIn={isBreakIn}).");

        mount.MountLevel(AppScopeMount.BuildDescriptor(session.Geography), level =>
        {
            if (isBreakIn)
                level.Get<LevelBreakInRules>().ClearBreakInShopkeeperFlats();
        });
    }

    /// <summary>Exits a 3D building interior or wilderness dungeon back to saved outdoor coordinates.</summary>
    public virtual void ExitInteriorToOutside()
    {
        if (mount.ActiveWorld == null)
            return;

        var session = mount.ActiveWorld.Get<WorldSession>();
        var hasHeading = mount.ActiveLevel != null;
        var interiorHeading = hasHeading ? mount.ActiveLevel!.Get<LevelPlayerMotor>().Heading : 0;
        var transitions = mount.ActiveWorld.Get<WorldAreaTransitions>();
        transitions.PrepareExitInterior(interiorHeading, hasHeading, out var savedPos, out var returnHeading);
        mount.SetInteriorMusicTrack(string.Empty);
        var loc = session.Geography.Location;
        log.Info($"Exiting interior to {loc.AreaKind} '{loc.LocationName}' ({savedPos.X >> 7},{savedPos.Y >> 7}) h={returnHeading}.");
        mount.MountLevel(AppScopeMount.BuildDescriptor(session.Geography), null);
    }

    /// <summary>Leaves a city through a city gate into the surrounding wilderness.</summary>
    public virtual void EnterWildernessFromCity(Vec3i cityPos, int heading, Vec2i gateTile)
    {
        if (mount.ActiveWorld == null)
            return;

        var session = mount.ActiveWorld.Get<WorldSession>();
        mount.ActiveWorld.Get<WorldAreaTransitions>().PrepareWildernessFromCity(cityPos, heading, gateTile);
        mount.SetInteriorMusicTrack(string.Empty);
        mount.MountLevel(AppScopeMount.BuildDescriptor(session.Geography), null);
    }

    /// <summary>Re-enters the active city from the surrounding wilderness through the city gate.</summary>
    public virtual void EnterCityFromWilderness()
    {
        if (mount.ActiveWorld == null)
            return;

        mount.ActiveWorld.Get<WorldAreaTransitions>().PrepareCityFromWilderness();
        mount.SetInteriorMusicTrack(string.Empty);
        EnterActiveLevel();
    }

    /// <summary>Enters a procedural wilderness dungeon while preserving saved wilderness return coordinates.</summary>
    public virtual void EnterWildernessDungeon()
    {
        if (mount.ActiveWorld == null)
            return;

        mount.ActiveWorld.Get<WorldAreaTransitions>().PrepareWildernessDungeon();
        mount.SetInteriorMusicTrack(string.Empty);
        EnterActiveLevel();
    }

    /// <summary>Resumes the currently loaded <see cref="LevelScope"/> without reloading geometry.</summary>
    public virtual void ResumeCurrentLevel()
    {
        if (mount.ActiveLevel == null)
        {
            EnterActiveLevel();
            return;
        }

        var prev = mount.CurrentState;

        if (mount.ActiveWorld != null
            && (prev is CharSheetState or LogbookState or TravelMapState
                || (prev is ShopServiceState shop && shop.Runtime.Flags.VisitedSpellmaker)))
        {
            var grid = mount.ActiveLevel.Get<LevelVoxelGrid>();
            var clearDungeonFloorRow = prev is CharSheetState sheet && sheet.VisitedEquipmentPage;
            mount.ActiveWorld.Get<WorldSession>().State.Carryover.Render.MarkSubscreenRelocatedPlanes(
                grid.Meta.AreaKind,
                grid.WallPlane,
                grid.Meta.MapSize,
                clearDungeonFloorRow);
        }

        mount.OpenLevelState<LevelPlayState>(play =>
        {
            play.SkipAreaArrivalMusicOnNextLoad = true;

            if (prev is NpcTalkState or ShopServiceState or LoadSaveState)
                play.SkipFadeInOnNextLoad = true;
            else if (prev is AutomapState or CharSheetState or LogbookState or TravelMapState)
                play.UseSlowFadeInOnNextLoad = true;
        });
    }

    /// <summary>Opens the 2-page Character Sheet (optionally with <paramref name="levelUpBonusPoints"/> to allocate).</summary>
    public virtual void OpenCharSheet(int levelUpBonusPoints) =>
        mount.OpenLevelState<CharSheetState>(sheet => sheet.ConfigureLevelUpBonus(levelUpBonusPoints));

    /// <summary>Opens the interactive Automap screen for the active level.</summary>
    public virtual void OpenAutomap() => mount.OpenLevelState<AutomapState>(null);

    /// <summary>Opens the Logbook journal screen.</summary>
    public virtual void OpenLogbook() => mount.OpenLevelState<LogbookState>(null);

    /// <summary>Opens the Tamriel World and Province Fast-Travel Map.</summary>
    public virtual void OpenTravelMap() => OpenTravelMap(false);

    /// <summary>Opens the Tamriel World and Province Fast-Travel Map with optional indoor fast-travel override.</summary>
    public virtual void OpenTravelMap(bool allowIndoorOverride)
    {
        mount.ActiveLevel?.Get<LevelFloorReload>().SaveCurrentLevelStates();
        mount.OpenWorldState<TravelMapState>(map => map.AllowIndoorOverride = allowIndoorOverride);
    }

    /// <summary>Opens a City Shop, Tavern, Temple, Mages Guild, or Palace screen.</summary>
    public virtual void OpenShop(ArenaShopKind kind) =>
        mount.OpenLevelState<ShopServiceState>(shop => shop.Configure(kind));

    /// <summary>Opens interactive NPC dialogue targeting a live townsfolk Ent in the active level.</summary>
    public virtual void OpenNpcTalk(EntMutIdx npcActor) =>
        mount.OpenLevelState<NpcTalkState>(talk => talk.Configure(npcActor));

    /// <summary>Opens interactive NPC dialogue configured from an explicit deterministic seed, gender, race, and class.</summary>
    public virtual void OpenNpcTalk(ushort npcSeed, bool isFemale, int raceIndex, int classIndex) =>
        mount.OpenLevelState<NpcTalkState>(talk => talk.Configure(npcSeed, isFemale, raceIndex, classIndex));

    /// <summary>Plays a parameterized dream, staff piece vision, warning, or palace audience scene.</summary>
    public virtual void OpenVision(VisionRequest request) =>
        mount.OpenWorldState<VisionState>(vision => vision.Configure(request));

    /// <summary>Plays the Victory or Defeat ending sequence.</summary>
    public virtual void PlayEnding(bool isVictory)
    {
        if (!mount.HasActiveWorld)
        {
            ReturnToTitleMenu();
            return;
        }

        mount.UnloadLevel();
        mount.OpenWorldState<EndingSequenceState>(ending => ending.Configure(isVictory));
    }

    /// <summary>Loads a save slot into a fresh <see cref="WorldScope"/> and enters its level.</summary>
    public virtual bool TryLoadSaveSlot(SaveSlotSummary summary)
    {
        if (!saveCatalog.TryReadSlot(summary, out var snapshot))
            return false;

        uint? preservedRng = mount.ActiveWorld?.Get<WorldSession>().Rng.Seed;
        int? previousCeilingHeight = mount.ActiveLevel?.Get<LevelVoxelGrid>().Meta.CeilingHeight;
        var world = mount.CreateWorld($"ArenaRE loaded slot {summary.SlotIndex:D2}");
        var session = world.Get<WorldSession>();

        if (previousCeilingHeight.HasValue)
            session.State.Carryover.PreviousAreaCeilingHeight = previousCeilingHeight.Value;

        if (preservedRng.HasValue)
            session.Rng.Seed = preservedRng.Value;

        if (ConsumeTitleLoadGameSetup())
        {
            session.Geography.RollDailyWeather(session.Rng, 0);
            preservedRng = session.Rng.Seed;
        }

        world.Get<WorldSaveReader>().ApplySave(snapshot.Value);

        if (preservedRng.HasValue)
            session.Rng.Seed = preservedRng.Value;

        var name = session.Player.Identity.Name;
        var mif = session.Geography.Location.ActiveMifName;
        log.Info($"Loaded save slot {summary.SlotIndex:D2} ('{summary.Label}'): {name} in {mif}.");
        EnterActiveLevel();
        return true;
    }

    /// <summary>Unloads the active <see cref="LevelScope"/> cleanly.</summary>
    public void UnloadLevel() => mount.UnloadLevel();

    /// <summary>Unloads the active level and <see cref="WorldScope"/> cleanly.</summary>
    public void UnloadWorld() => mount.UnloadWorld();

    /// <summary>Records first-time title-menu load entry so initial world setup weather rolls run once.</summary>
    protected void MarkTitleLoadEntered(bool returnToTitle)
    {
        if (!returnToTitle || hasRunTitleGameSetup)
            return;

        hasRunTitleGameSetup = true;
        pendingTitleLoadGameSetup = true;
    }

    /// <summary>Consumes the one-time title-menu load setup flag before applying a loaded save.</summary>
    protected bool ConsumeTitleLoadGameSetup()
    {
        if (!pendingTitleLoadGameSetup)
            return false;

        pendingTitleLoadGameSetup = false;
        return true;
    }

    /// <summary>Updates the active interior music track for subclasses managing headless level mounts.</summary>
    protected void SetActiveInteriorMusicTrack(string track) => mount.SetInteriorMusicTrack(track);
}
