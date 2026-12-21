namespace ArenaRE;

/// <summary>Groups the in-game exploration, scroll, character sheet, and dialogue Modern UI views.</summary>
[App]
public class ModernPlayScreenViews(
    ModernHudView hud,
    ModernGameplayInputDriver gameplayInput,
    ModernScrollView scroll,
    ModernCharSheetView charSheet,
    ModernNpcTalkView npcTalk,
    ModernShopView shop,
    ModernSpellmakerView spellmaker)
{
    /// <summary>Gets the Modern Gameplay HUD view.</summary>
    public ModernHudView Hud => hud;
    /// <summary>Gets the Modern KBM/Controller first-person gameplay input driver.</summary>
    public ModernGameplayInputDriver GameplayInput => gameplayInput;
    /// <summary>Gets the Unified Parchment Scroll view (Automap, Tamriel, Journal).</summary>
    public ModernScrollView Scroll => scroll;
    /// <summary>Gets the 3-column Character Sheet and Equipment view.</summary>
    public ModernCharSheetView CharSheet => charSheet;
    /// <summary>Gets the Modern NPC Dialogue overlay view.</summary>
    public ModernNpcTalkView NpcTalk => npcTalk;
    /// <summary>Gets the Modern Shop, Tavern, Mages Guild, Temple, and Palace overlay view.</summary>
    public ModernShopView Shop => shop;
    /// <summary>Gets the Illuminated Parchment Modern Spellmaker view.</summary>
    public ModernSpellmakerView Spellmaker => spellmaker;
}
