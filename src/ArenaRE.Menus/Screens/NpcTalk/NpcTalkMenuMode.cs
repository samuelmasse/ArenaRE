namespace ArenaRE;

/// <summary>Active sub-screen inside <see cref="NpcTalkState"/>.</summary>
public enum NpcTalkMenuMode
{
    /// <summary>Top-level <c>ASK ABOUT ?</c> stacked menu.</summary>
    MainMenu = 0,
    /// <summary>Scrollable <c>Where is...</c> category picker (<c>POPUP11.IMG</c>).</summary>
    WhereIsCategory = 1,
    /// <summary>Scrollable specific named building picker (<c>NEWPOP.IMG</c>).</summary>
    WhereIsSpecific = 2,
    /// <summary><c>Rumor Type</c> stacked sub-menu (<c>General</c>, <c>Work</c>).</summary>
    RumorsMenu = 3,
    /// <summary>Modal centered marble text reply box.</summary>
    TextReply = 4,
}
