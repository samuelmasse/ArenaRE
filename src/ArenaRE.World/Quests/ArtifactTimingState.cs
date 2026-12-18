namespace ArenaRE;

/// <summary>Informant rumor start timestamp and wait window for an <see cref="ArtifactQuestState"/>.</summary>
public struct ArtifactTimingState
{
    /// <summary>Tamriel clock minutes when the artifact rumor was first heard.</summary>
    public uint StartTime;

    /// <summary>Informant availability window in days (rolled in 2..7).</summary>
    public byte WaitDays;
}
