namespace ArenaRE;

/// <summary>Level-scoped HUD animation and display state shared across classic HUD renderers.</summary>
[Level]
public class LevelHudState
{
    private LevelHudWeaponAnimState weapon;
    private LevelHudSpellHandState spellHands;
    private LevelHudDisplayState display = new() { CompassVisible = true };

    /// <summary>Gets a mutable reference to weapon animation state.</summary>
    public ref LevelHudWeaponAnimState Weapon => ref weapon;

    /// <summary>Gets a mutable reference to dual spell-casting hand animation state.</summary>
    public ref LevelHudSpellHandState SpellHands => ref spellHands;

    /// <summary>Gets a mutable reference to compass, portrait, and explicit frame override state.</summary>
    public ref LevelHudDisplayState Display => ref display;
}
