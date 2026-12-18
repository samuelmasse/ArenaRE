namespace ArenaRE;

/// <summary>Cached UI hit-test rectangles produced by the gameplay modal render pass.</summary>
public struct LevelPlayModalHits
{
    /// <summary>Camp stacked menu button rectangles.</summary>
    public Box2i[] CampRects;

    /// <summary>Quit confirmation Yes/No button rectangles.</summary>
    public Box2i[] QuitConfirmRects;

    /// <summary>Main Quest audience Yes/No button rectangles.</summary>
    public Box2i[] MainQuestYesNoRects;

    /// <summary>Active loot window or HUD bar-list layout.</summary>
    public ArenaListWindowLayout ListLayout;

    /// <summary>Inner text rectangle of the active inline text edit box.</summary>
    public Box2i LineEditTextRect;
}
