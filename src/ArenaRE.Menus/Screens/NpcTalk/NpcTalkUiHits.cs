namespace ArenaRE;

/// <summary>Cached UI hit-test rectangles produced during the last NPC dialogue render pass.</summary>
public struct NpcTalkUiHits
{
    /// <summary>Button hit rectangles of the active stacked menu.</summary>
    public Box2i[] LastMenuRects;
    /// <summary>Row and scroll button hit layout of the active scrollable list window.</summary>
    public ArenaListWindowLayout LastListLayout;
}
