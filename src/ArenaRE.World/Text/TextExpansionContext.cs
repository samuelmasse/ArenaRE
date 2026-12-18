namespace ArenaRE;

/// <summary>Mutable dialogue, place, quest, artifact, and shop haggle state supplied to <see cref="WorldTextEngine"/>.</summary>
public class TextExpansionContext
{
    /// <summary>Sentinel indicating no override seed is active for temple name expansion.</summary>
    public const uint NoTempleSeedOverride = 0xFFFF_FFFFu;

    private readonly TextNpcContext npc = new();
    private readonly TextPlaceContext place = new();
    private readonly TextWildAndClockContext world = new();
    private readonly TextQuestContext quest = new();
    private readonly TextArtifactContext artifact = new();
    private readonly TextHaggleContext haggle = new();

    /// <summary>Gets active speaker, grammatical gender register, and NPC seed state.</summary>
    public TextNpcContext Npc => npc;
    /// <summary>Gets building overrides, compass coordinates, and place source mode.</summary>
    public TextPlaceContext Place => place;
    /// <summary>Gets wilderness/dungeon coordinates, default place words, temple/ruler seeds, and clock override.</summary>
    public TextWildAndClockContext World => world;
    /// <summary>Gets quest string overrides and active quest record parameters.</summary>
    public TextQuestContext Quest => quest;
    /// <summary>Gets main-quest stage, artifact indices, dungeon provinces, and informant negotiation state.</summary>
    public TextArtifactContext Artifact => artifact;
    /// <summary>Gets merchant, item, pricing, and category fields for shop haggle formatting.</summary>
    public TextHaggleContext Haggle => haggle;

    /// <summary>Resets transient dialogue, NPC, building, and haggle overrides for a new conversation.</summary>
    public void ResetForDialogue(bool playerIsFemale)
    {
        npc.ResetForDialogue(playerIsFemale);
        place.ResetForDialogue();
        world.ResetForDialogue();
        haggle.ResetForDialogue();
    }
}
