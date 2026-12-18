namespace ArenaRE;

/// <summary>Complete victory sequence plan emitted upon completing the endgame.</summary>
/// <param name="Steps">Ordered speech steps.</param>
/// <param name="HouseImageAsset">Epilogue background image asset.</param>
/// <param name="HouseTextId">Epilogue centered text ID.</param>
/// <param name="HouseTextColor">Epilogue VGA text color.</param>
/// <param name="HouseStartY">Starting vertical Y coordinate.</param>
/// <param name="HouseLineStepY">Vertical Y increment per line.</param>
public readonly record struct EndgameSequencePlan(
    IReadOnlyList<EndgameSequenceStep> Steps,
    string HouseImageAsset,
    ushort HouseTextId,
    byte HouseTextColor,
    ushort HouseStartY,
    ushort HouseLineStepY);
