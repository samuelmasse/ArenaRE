namespace ArenaRE;

/// <summary>Hit-test layout metrics captured during the most recent character creation render pass.</summary>
public struct CharCreationRenderOutput
{
    public Box2i[] MenuRects;
    public ArenaListWindowLayout ClassListLayout;
}
