namespace ArenaRE;

/// <summary>PIT-paced 18.2065 Hz level simulation orchestrator for <see cref="LevelScope"/>.</summary>
[Level]
public class LevelSimulation(
    WorldSession session,
    LevelSimulationPhaseRunner phases,
    LevelSimulationAtmosphere atmosphere)
{
    /// <summary>Number of 18.2065 Hz PIT ticks per gameplay frame.</summary>
    public const int PitTicksPerGameFrame = 1;

    /// <summary>Real-time duration of one gameplay frame in seconds (~54.925 ms).</summary>
    public const double SecondsPerGameFrame = WorldClock.SecondsPerPitTick * PitTicksPerGameFrame;

    private readonly List<Action> tickExtensions = [];
    private int tickCounter;
    private int pitTickCarry;

    /// <summary>Gets the canonical <c>.XMI</c> filename corresponding to <see cref="ActiveDungeonSongTrack"/>.</summary>
    public string? ActiveDungeonXmiTrack => atmosphere.ActiveDungeonXmiTrack;

    /// <summary>Gets or sets total gameplay frames elapsed in this level.</summary>
    public int TickCounter
    {
        get => tickCounter;
        set => tickCounter = value;
    }

    /// <summary>Gets or sets the selected dungeon music track code (e.g. <c>F2KZZ</c>).</summary>
    public string? ActiveDungeonSongTrack
    {
        get => atmosphere.ActiveDungeonSongTrack;
        set => atmosphere.ActiveDungeonSongTrack = value;
    }

    /// <summary>Gets or sets the cached dungeon floor level index used for music selection (-1 = none).</summary>
    public int LastDungeonSongLevel
    {
        get => atmosphere.LastDungeonSongLevel;
        set => atmosphere.LastDungeonSongLevel = value;
    }

    /// <summary>Registers an additional per-game-frame subsystem callback.</summary>
    public void AddTickExtension(Action callback) => tickExtensions.Add(callback);

    /// <summary>Executes pre-render actors, projectiles, walk bob, and doors before rendering the 3D view.</summary>
    public void StepPreRender() => phases.StepPreRender();

    /// <summary>Executes post-render physics, doors, combat, magic, atmosphere, extensions, and optional PIT advance.</summary>
    public void StepPostRender(
        LevelControlInput input,
        bool advancePitTick,
        bool deferClockMinuteTick,
        bool deferGuardCountdown)
    {
        tickCounter++;
        var alreadyDead = session.Player.IsDead;
        var clockAdvance = phases.StepPostRenderCore(input, deferClockMinuteTick || alreadyDead, deferGuardCountdown);
        atmosphere.StepAnimatedFlats(tickCounter);
        atmosphere.UpdateAreaMusic();

        for (var i = 0; i < tickExtensions.Count; i++)
            tickExtensions[i]();

        if (!deferClockMinuteTick && !alreadyDead)
            phases.ApplyClockMinuteAdvance(clockAdvance);

        if (advancePitTick)
            session.Clock.AdvancePitTicks(PitTicksPerGameFrame);
    }

    /// <summary>Consumes pending crime alerts and ticks the city guard arrival countdown.</summary>
    public void StepGuardAlertsAndCountdown() => phases.StepGuardAlertsAndCountdown();

    /// <summary>Executes the deferred minute-boundary advance after a field rest tick finishes.</summary>
    public void StepDeferredClockMinuteTick() => phases.StepDeferredClockMinuteTick();

    /// <summary>Advances the simulation by <paramref name="deltaSeconds"/> using 18.2065 Hz PIT tick accumulation.</summary>
    public void Update(double deltaSeconds, LevelControlInput input)
    {
        phases.TryInteractIfPressed(input.InteractPressed);
        var clockAdvance = session.Clock.AccumulateRealTime(deltaSeconds, out var pitTicks);
        pitTickCarry += pitTicks;
        var gameFrames = Math.Min(pitTickCarry / PitTicksPerGameFrame, 4);
        pitTickCarry -= (pitTickCarry / PitTicksPerGameFrame) * PitTicksPerGameFrame;

        for (var t = 0; t < gameFrames; t++)
        {
            tickCounter++;
            var minSlice = t == 0 ? clockAdvance.MinutesElapsed : 0;
            phases.StepRealTimeCore(input, minSlice, t == 0);
            atmosphere.StepAnimatedFlats(tickCounter);
            atmosphere.UpdateAreaMusic();

            for (var i = 0; i < tickExtensions.Count; i++)
                tickExtensions[i]();
        }

        phases.ApplyClockMinuteAdvance(clockAdvance);
    }

    /// <summary>Runs dungeon floor music selection immediately after an in-place floor transition.</summary>
    public void RefreshDungeonFloorMusic() => atmosphere.UpdateAreaMusic();

    /// <summary>Removes any static flat Ent at (<paramref name="tx"/>, <paramref name="ty"/>, <paramref name="flatIndex"/>).</summary>
    public bool RemoveStaticFlat(int tx, int ty, int flatIndex) => atmosphere.RemoveStaticFlat(tx, ty, flatIndex);
}
