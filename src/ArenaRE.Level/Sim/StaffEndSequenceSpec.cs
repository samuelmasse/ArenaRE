namespace ArenaRE;

/// <summary>Ordered cinematic and dialogue identifiers for the Staff of Chaos endgame sequence.</summary>
/// <param name="MovieNames">Four endgame movie filenames.</param>
/// <param name="SpeechTextIds">Three endgame dialogue text IDs.</param>
/// <param name="HouseTextId">Final scrolling epilogue text ID.</param>
/// <param name="HouseTextLines">Split lines of the house epilogue text.</param>
public readonly record struct StaffEndSequenceSpec(
    IReadOnlyList<string> MovieNames,
    IReadOnlyList<ushort> SpeechTextIds,
    ushort HouseTextId,
    IReadOnlyList<string> HouseTextLines);
