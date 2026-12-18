namespace ArenaRE;

/// <summary>Reusable active and reflected target lists shared across spell dispatch passes.</summary>
public class MagicTargetLists
{
    private readonly List<MagicSpellTarget> active = [];
    private readonly List<MagicSpellTarget> reflected = [];

    /// <summary>Gets the active target queue for the currently resolving spell cast.</summary>
    public List<MagicSpellTarget> Active => active;

    /// <summary>Gets targets queued by Spell Reflection during the current pass.</summary>
    public List<MagicSpellTarget> Reflected => reflected;
}
