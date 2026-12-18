namespace ArenaRE;

/// <summary>Complete metadata for one of Arena's 17 visual Spellmaker effect forms.</summary>
/// <param name="FormIndex">0-based visual form index (0..16).</param>
/// <param name="FormNumber">1-based form table number (1..17).</param>
/// <param name="FormIconIndex">Visual form/icon identifier.</param>
/// <param name="RawFormByte">Raw form dispatch byte.</param>
/// <param name="FormPictureName">Formatted form image filename.</param>
/// <param name="Cost">Cost formula selector and factor triple.</param>
/// <param name="LowestTarget">Lowest permitted target index (0..4) or 0xFFFF when fixed.</param>
/// <param name="Controls">All numeric and checkbox controls defined by this form.</param>
public readonly record struct SpellmakerFormDescriptor(
    int FormIndex,
    int FormNumber,
    int FormIconIndex,
    byte RawFormByte,
    string FormPictureName,
    SpellmakerFormCostSpec Cost,
    ushort LowestTarget,
    IReadOnlyList<SpellmakerControlDescriptor> Controls);
