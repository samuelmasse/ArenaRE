namespace ArenaRE;

/// <summary>Outcome of speaking to a tavern informant during the Artifact Quest chain.</summary>
public enum InformantTalkOutcome
{
    /// <summary>Talker is not the active informant, or is wanted or already told.</summary>
    NotInformant,

    /// <summary>Informant wait timer expired; active, told, and met flags cleared.</summary>
    Expired,

    /// <summary>Price not yet fixed: launch haggle with returned parameters.</summary>
    NeedHaggle,

    /// <summary>Price already fixed: present Yes/No/Leave paid confirmation.</summary>
    NeedPaidConfirm,

    /// <summary>Deal accepted or paid: Map Dungeon revealed and logged.</summary>
    DealAccepted,

    /// <summary>Player declined or left without paying.</summary>
    NoDeal,

    /// <summary>Player selected Yes in paid dialog but lacks sufficient gold.</summary>
    NotEnoughGold,
}
