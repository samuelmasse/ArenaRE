namespace ArenaRE;

/// <summary>Outcome returned by daily artifact charms such as King Orgnum's Coffer and Skeleton's Key.</summary>
public enum MagicCharmOutcome : byte
{
    /// <summary>Charm activated successfully for the current Tamriel day.</summary>
    Activated = 0,

    /// <summary>Charm was already used on the current Tamriel day of the year.</summary>
    AlreadyUsed = 1,

    /// <summary>Charm's durability dropped below zero and it vanished.</summary>
    Broken = 2,
}
