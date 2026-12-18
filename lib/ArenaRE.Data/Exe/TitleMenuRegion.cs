namespace ArenaRE;

/// <summary>Clickable control region extracted from executable UI region tables.</summary>
public readonly record struct TitleMenuRegion(MainMenuAction Action, Box2i Bounds, char Hotkey);
