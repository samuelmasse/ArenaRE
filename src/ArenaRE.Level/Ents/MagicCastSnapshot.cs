namespace ArenaRE;

/// <summary>Captured spell cast record carried in-flight by a spell projectile Ent.</summary>
public struct MagicCastSnapshot
{
    public SpellDefinition Spell;
    public int SpellId;
    public MagicSpellTarget Caster;
    public int CasterLevel;
    public ushort Flags;
    public EntMutIdx AuxActor;
    public bool HasAuxActor;
}
