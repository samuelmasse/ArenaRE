namespace ArenaRE;

/// <summary>Selects between authentic classic 320x200 UI and reorganized retro-textured Modern UI.</summary>
public enum ArenaUiMode
{
    /// <summary>Classic 320x200 Arena bottom HUD bar, software cursor, and 4:3 menu layouts.</summary>
    Classic = 0,

    /// <summary>Full-height 16:9 retro-textured AlvorKit UI HUD, native OS cursor, and unified widescreen menus.</summary>
    Modern = 1,
}
