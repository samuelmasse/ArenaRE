namespace ArenaRE;

/// <summary>Classic 320x200 screen-space hitboxes for <c>SPELLMKR.IMG</c> and <c>BUYSPELL.IMG</c>.</summary>
public static class ShopServiceLayout
{
    /// <summary>SPELLMKR.IMG Effects button hitbox.</summary>
    public static readonly Box2i SmEffectsRect = new(new(18, 72), new(52, 79));

    /// <summary>SPELLMKR.IMG Target button hitbox.</summary>
    public static readonly Box2i SmTargetRect = new(new(18, 60), new(49, 69));

    /// <summary>SPELLMKR.IMG Element button hitbox.</summary>
    public static readonly Box2i SmElementRect = new(new(203, 49), new(242, 56));

    /// <summary>SPELLMKR.IMG Spell Name input field hitbox.</summary>
    public static readonly Box2i SmNameRect = new(new(69, 47), new(200, 56));

    /// <summary>SPELLMKR.IMG Clear button hitbox.</summary>
    public static readonly Box2i SmClearRect = new(new(10, 188), new(53, 197));

    /// <summary>SPELLMKR.IMG Buy button hitbox.</summary>
    public static readonly Box2i SmBuyRect = new(new(202, 188), new(243, 197));

    /// <summary>SPELLMKR.IMG Exit button hitbox.</summary>
    public static readonly Box2i SmExitRect = new(new(287, 188), new(305, 197));

    /// <summary>Spell preview Choose Another Spell button hitbox.</summary>
    public static readonly Box2i PreviewBackRect = new(new(5, 184), new(105, 199));

    /// <summary>Spell preview Buy This Spell button hitbox.</summary>
    public static readonly Box2i PreviewBuyRect = new(new(120, 184), new(190, 199));

    /// <summary>Spell preview Exit button hitbox.</summary>
    public static readonly Box2i PreviewExitRect = new(new(285, 184), new(310, 199));
}
