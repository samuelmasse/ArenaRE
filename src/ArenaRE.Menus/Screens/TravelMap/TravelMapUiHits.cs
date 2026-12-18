namespace ArenaRE;

/// <summary>Cached UI hit-test rectangles produced during the last travel map render pass.</summary>
public struct TravelMapUiHits
{
    /// <summary>Stacked Yes/No menu rectangles during <see cref="TravelPhase.UnwellConfirm"/>.</summary>
    public Box2i[] StackedMenuRects;
    /// <summary>Search list window layout during <see cref="TravelPhase.SearchList"/>.</summary>
    public ArenaListWindowLayout SearchListLayout;
}
