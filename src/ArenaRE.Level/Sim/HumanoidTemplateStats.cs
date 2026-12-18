namespace ArenaRE;

/// <summary>Identity and vital pool stats rolled for a newly generated humanoid opponent.</summary>
/// <param name="ClassByte">Raw class byte encoding class index and spellcaster/crit bits.</param>
/// <param name="Level">Zero-based or explicit NPC level.</param>
/// <param name="RaceIndex">Zero-based race index (0..7).</param>
/// <param name="Sex">Sex byte (0=Male, 1=Female).</param>
/// <param name="PortraitId">Rolled portrait sprite index.</param>
/// <param name="FaceIndex">Rolled face variant index.</param>
/// <param name="MaxHp">Rolled maximum hit points.</param>
/// <param name="CurrentSp">Rolled starting spell points.</param>
public readonly record struct HumanoidTemplateStats(
    byte ClassByte,
    int Level,
    byte RaceIndex,
    byte Sex,
    byte PortraitId,
    byte FaceIndex,
    int MaxHp,
    int CurrentSp);
