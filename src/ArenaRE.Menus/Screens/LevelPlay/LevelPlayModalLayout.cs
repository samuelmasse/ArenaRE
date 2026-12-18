namespace ArenaRE;

/// <summary>Classic 320x200 screen-space hitboxes for the <c>OP.IMG</c> options panel.</summary>
public static class LevelPlayModalLayout
{
    /// <summary>Options panel New Game button rectangle.</summary>
    public static readonly Box2i OptNewRect = new(new(0, 118), new(64, 146));

    /// <summary>Options panel Load Game button rectangle.</summary>
    public static readonly Box2i OptLoadRect = new(new(65, 118), new(128, 146));

    /// <summary>Options panel Save Game button rectangle.</summary>
    public static readonly Box2i OptSaveRect = new(new(129, 118), new(192, 146));

    /// <summary>Options panel Quit button rectangle.</summary>
    public static readonly Box2i OptQuitRect = new(new(193, 118), new(256, 146));

    /// <summary>Options panel Resume button rectangle.</summary>
    public static readonly Box2i OptResumeRect = new(new(257, 118), new(319, 146));

    /// <summary>Options panel SFX volume up arrow rectangle.</summary>
    public static readonly Box2i OptSoundUpRect = new(new(45, 79), new(62, 87));

    /// <summary>Options panel Music volume up arrow rectangle.</summary>
    public static readonly Box2i OptMusicUpRect = new(new(119, 79), new(135, 87));

    /// <summary>Options panel SFX volume down arrow rectangle.</summary>
    public static readonly Box2i OptSoundDnRect = new(new(45, 104), new(62, 111));

    /// <summary>Options panel Music volume down arrow rectangle.</summary>
    public static readonly Box2i OptMusicDnRect = new(new(119, 104), new(135, 111));

    /// <summary>Options panel Detail slider rectangle.</summary>
    public static readonly Box2i OptDetailRect = new(new(203, 92), new(302, 99));
}
