namespace ArenaRE;

/// <summary>6-byte failed Palace quest history entry (8 slots, 100-day retention).</summary>
/// <param name="Stage">Failed quest stage byte (0xFF = unused slot).</param>
/// <param name="Place">Giver settlement packed location ID byte.</param>
/// <param name="ExpireMinutes">Tamriel clock minutes when this failed record expires.</param>
public record struct FailedQuestHistoryEntry(byte Stage, byte Place, uint ExpireMinutes)
{
    /// <summary>Unused failed-quest slot sentinel.</summary>
    public const byte EmptyStage = 0xFF;

    /// <summary>Failed quest retention window in Tamriel minutes (100 days).</summary>
    public const uint RetentionMinutes = 0x0002_3280u;
}
