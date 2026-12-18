namespace ArenaRE;

/// <summary>Outcome of picking up a Staff of Chaos piece flat.</summary>
/// <param name="PieceCompleted">Whether a Staff of Chaos piece was awarded and counted.</param>
/// <param name="IsFinalPiece">Whether all 8 pieces were already assembled, triggering the endgame sequence.</param>
/// <param name="XpAwarded">Experience points awarded for completing the piece.</param>
/// <param name="BsaTextId">Archive text ID displayed for this pickup.</param>
/// <param name="Text">Resolved and expanded text when the text catalog is loaded.</param>
/// <param name="EndSequence">Populated endgame sequence specification when <paramref name="IsFinalPiece"/> is <c>true</c>.</param>
public readonly record struct StaffPiecePickupResult(
    bool PieceCompleted,
    bool IsFinalPiece,
    uint XpAwarded,
    ushort BsaTextId,
    string Text,
    StaffEndSequenceSpec? EndSequence);
