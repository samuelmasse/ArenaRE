namespace ArenaRE;

/// <summary>Highest-priority portrait overlay condition resolved for <c>STATUS.CIF</c>.</summary>
public enum HudPortraitStatus
{
    /// <summary>Healthy normal status (<c>STATUS.CIF</c> frame 0).</summary>
    Normal = 0,
    /// <summary>Active timed spell or magic shield without overriding afflictions (<c>STATUS.CIF</c> frame 4).</summary>
    ActiveSpell = 1,
    /// <summary>Critically low hit points (<c>Hp &lt;= MaxHp / 10</c>, <c>STATUS.CIF</c> frame 3).</summary>
    LowHp = 2,
    /// <summary>Intoxicated or drunk (<c>STATUS.CIF</c> frame 2).</summary>
    Drunk = 3,
    /// <summary>Poisoned (<c>STATUS.CIF</c> frame 2).</summary>
    Poisoned = 4,
    /// <summary>Diseased (<c>STATUS.CIF</c> frame 1).</summary>
    Diseased = 5,
    /// <summary>Paralyzed or held (<c>STATUS.CIF</c> frame 4).</summary>
    Paralyzed = 6,
    /// <summary>Dead (<c>STATUS.CIF</c> frame 3).</summary>
    Dead = 7,
}
