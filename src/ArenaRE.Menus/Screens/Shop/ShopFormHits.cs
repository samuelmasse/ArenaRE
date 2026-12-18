namespace ArenaRE;

/// <summary>Cached screen-space origin and control hitboxes for an active Spellmaker parameter form.</summary>
public struct ShopFormHits
{
    /// <summary>Top-left screen origin of the form graphic.</summary>
    public Vec2i Origin;

    /// <summary>Screen-space Done button hitbox.</summary>
    public Box2i DoneRect;

    /// <summary>Screen-space hitboxes for each parameter form control.</summary>
    public Box2i[] ControlRects;
}
