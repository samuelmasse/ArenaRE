namespace ArenaRE;

/// <summary>Aggregated UI hit-test rectangles produced during the last shop render pass.</summary>
public struct ShopRenderHits
{
    /// <summary>Stacked menu option hitboxes.</summary>
    public Box2i[] MenuRects;

    /// <summary>Scrollable popup list window hit layout.</summary>
    public ArenaListWindowLayout ListLayout;

    /// <summary>Haggle modal button hitboxes.</summary>
    public ShopHaggleHits Haggle;

    /// <summary>Numeric and Yes/No modal button hitboxes.</summary>
    public ShopModalHits Modals;

    /// <summary>Spellmaker parameter form control hitboxes.</summary>
    public ShopFormHits Form;

    /// <summary>Resets all per-frame hitboxes before a new render pass.</summary>
    public void Reset()
    {
        MenuRects = [];
        Haggle = default;
        Modals = default;
        Form = new ShopFormHits { ControlRects = [] };
    }
}
