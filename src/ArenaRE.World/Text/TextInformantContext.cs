namespace ArenaRE;

/// <summary>Informant seed, timer start minute, wait duration in days, and negotiated price for artifact quest macros.</summary>
public class TextInformantContext
{
    private uint seed = 1u;
    private uint startMinutes;
    private byte waitDays;
    private ushort price;

    /// <summary>Gets a reference to the 32-bit artifact/informant seed.</summary>
    public ref uint Seed => ref seed;
    /// <summary>Gets a reference to the informant timer start minute.</summary>
    public ref uint StartMinutes => ref startMinutes;
    /// <summary>Gets a reference to the informant wait duration in days.</summary>
    public ref byte WaitDays => ref waitDays;
    /// <summary>Gets a reference to the informant or artifact negotiated gold price.</summary>
    public ref ushort Price => ref price;
}
