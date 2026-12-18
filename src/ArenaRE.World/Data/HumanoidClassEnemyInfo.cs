namespace ArenaRE;

/// <summary>Runtime descriptor for one of the 18 humanoid enemy classes (CreatureTypeId 24..41).</summary>
public readonly record struct HumanoidClassEnemyInfo(
    HumanoidClassIdentity Identity,
    HumanoidClassFlags Flags,
    HumanoidClassSkills Skills);
