namespace ArenaRE;

/// <summary>Decoded 24-byte equipment store repair queue slot from RE*.00..09.</summary>
public readonly record struct DosRepairSlotRecord(bool IsOccupied, uint ReadyTimeMinutes, byte[] RawItem19);
