namespace ArenaRE;

/// <summary>Dual-phase countdown timers, repeat periods, and Phase B continuation mode for an active timed effect.</summary>
public class EffectTiming
{
    private int timerMinutes;
    private int periodMinutes;
    private int remainingTicks;
    private int durationMinutes;
    private int phaseBTimerMinutes;
    private int phaseBPeriodMinutes;
    private ushort phaseBModeOrLeft;

    /// <summary>Gets a reference to remaining minutes or ticks until the next Phase A trigger.</summary>
    public ref int TimerMinutes => ref timerMinutes;
    /// <summary>Gets a reference to the Phase A repeat period in minutes or ticks.</summary>
    public ref int PeriodMinutes => ref periodMinutes;
    /// <summary>Gets a reference to remaining Phase A ticks before transitioning to Phase B.</summary>
    public ref int RemainingTicks => ref remainingTicks;
    /// <summary>Gets a reference to initial Phase A duration in minutes or ticks.</summary>
    public ref int DurationMinutes => ref durationMinutes;
    /// <summary>Gets a reference to remaining minutes or ticks until the next Phase B trigger.</summary>
    public ref int PhaseBTimerMinutes => ref phaseBTimerMinutes;
    /// <summary>Gets a reference to the Phase B restoration repeat period.</summary>
    public ref int PhaseBPeriodMinutes => ref phaseBPeriodMinutes;
    /// <summary>Gets a reference to the Phase B remaining count or continuation sentinel.</summary>
    public ref ushort PhaseBModeOrLeft => ref phaseBModeOrLeft;

    /// <summary>Resets all timing counters to zero.</summary>
    public void Clear()
    {
        timerMinutes = 0;
        periodMinutes = 0;
        remainingTicks = 0;
        durationMinutes = 0;
        phaseBTimerMinutes = 0;
        phaseBPeriodMinutes = 0;
        phaseBModeOrLeft = 0;
    }
}
