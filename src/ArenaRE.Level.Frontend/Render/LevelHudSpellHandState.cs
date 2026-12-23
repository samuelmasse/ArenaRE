namespace ArenaRE;

/// <summary>First-person dual spell-casting hand animation state.</summary>
public struct LevelHudSpellHandState
{
    public int SpellCastElement;
    public int SpellCastFrame;
    public int SpellCastAnimTicks;
    public int LastDrawnElement;
    public int LastDrawnFrame;
    public bool DrewSpellHandsOnLastDraw;
}
