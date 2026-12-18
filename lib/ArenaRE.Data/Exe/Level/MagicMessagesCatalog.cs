namespace ArenaRE;

/// <summary>Spellcasting prompts, errors, and charm messages unpacked from the Arena executable.</summary>
public readonly record struct MagicMessagesCatalog(
    string SilencedError,
    string LowSpError,
    string PromptTouch,
    string PromptAim,
    string PromptArea,
    string AttrDrained,
    string CharmUsed,
    string GoldCharmFormat);
