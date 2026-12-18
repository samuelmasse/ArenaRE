namespace ArenaRE;

/// <summary>Cached button hitboxes produced by the numeric-input and Yes/No modal render passes.</summary>
public struct ShopModalHits
{
    /// <summary>Numeric input confirm button hitbox.</summary>
    public Box2i InputConfirmRect;

    /// <summary>Numeric input cancel button hitbox.</summary>
    public Box2i InputCancelRect;

    /// <summary>Yes/No primary confirmation button hitbox.</summary>
    public Box2i YesRect;

    /// <summary>Yes/No secondary decline button hitbox.</summary>
    public Box2i NoRect;

    /// <summary>Optional third confirmation button hitbox.</summary>
    public Box2i ThirdRect;
}
