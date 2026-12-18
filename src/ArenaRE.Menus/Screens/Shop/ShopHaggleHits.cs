namespace ArenaRE;

/// <summary>Cached button hitboxes produced by the haggle modal render pass.</summary>
public struct ShopHaggleHits
{
    /// <summary>Submit offer or middle negotiation button hitbox.</summary>
    public Box2i SubmitRect;

    /// <summary>Accept price or primary negotiation button hitbox.</summary>
    public Box2i AcceptRect;

    /// <summary>Walk away or cancel negotiation button hitbox.</summary>
    public Box2i WalkAwayRect;

    /// <summary>Alternate action button hitbox (for example repair Gold/Days toggle).</summary>
    public Box2i AltRect;
}
