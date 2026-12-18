namespace ArenaRE;

/// <summary>Main quest contact match inside a Palace, Temple, or Mages Guild.</summary>
/// <param name="IsContactHere">Whether the current Main Quest stage contact resides in this building.</param>
/// <param name="StageIndex">0..7 Staff of Chaos stage index (or 8 for Imperial Palace finale).</param>
/// <param name="ExpectedProvince">Required 0..8 province index.</param>
/// <param name="ExpectedTown">Required town name.</param>
/// <param name="ExpectedBuildingKind">Required building kind (1=Palace, 5=Temple, 7=MagesGuild).</param>
/// <param name="ExpectedTempleName">Required temple name when <paramref name="ExpectedBuildingKind"/> is 5.</param>
public readonly record struct MainQuestBuildingContact(
    bool IsContactHere,
    int StageIndex,
    int ExpectedProvince,
    string ExpectedTown,
    int ExpectedBuildingKind,
    string ExpectedTempleName);
