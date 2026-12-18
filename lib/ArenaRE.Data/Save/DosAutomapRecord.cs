namespace ArenaRE;

/// <summary>Single decoded 0x2004-byte slot record from AUTOMAP.00..09.</summary>
public record DosAutomapRecord(uint LocationKey, byte[] Seen16384, List<DosAutomapNote> Notes);
