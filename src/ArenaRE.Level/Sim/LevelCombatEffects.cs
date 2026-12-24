namespace ArenaRE;

/// <summary>Manages combat blood effect flats, projectile cleanup, and actor combat metadata lookup.</summary>
[Level]
public class LevelCombatEffects(
    AppArenaContent content,
    LevelEntArena arena,
    LevelEffectBag effects,
    LevelProjectileBag projectiles)
{
    private readonly List<EntMutIdx> pendingDisposals = [];

    /// <summary>Removes any active blood effect flat attached to actor slot <paramref name="actorSlot"/>.</summary>
    public void RemoveBloodEffectForActorSlot(int actorSlot)
    {
        if (actorSlot < 0)
            return;

        pendingDisposals.Clear();
        var ents = effects.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var fx = ents[i];

            if (fx.HasEffectOwnerSlot && fx.EffectOwnerSlot == actorSlot)
                pendingDisposals.Add(fx);
        }

        DisposePending();
    }

    /// <summary>Spawns a blood splatter effect flat at <paramref name="position"/>.</summary>
    public void SpawnBloodEffect(Vec3i position, int bloodFlat, int ownerActorSlot) =>
        SpawnBloodEffect(position, bloodFlat, ownerActorSlot, false);

    /// <summary>
    /// Spawns a blood splatter effect flat at <paramref name="position"/>, optionally deferring display by one render tick.
    /// </summary>
    public void SpawnBloodEffect(Vec3i position, int bloodFlat, int ownerActorSlot, bool deferOneRenderTick)
    {
        if (ownerActorSlot >= 0)
            RemoveBloodEffectForActorSlot(ownerActorSlot);

        var fx = arena.Alloc();
        fx.Kind = LevelEntKind.StaticFlat;
        fx.Position = new(position.X, position.Y, LevelCombatRules.BloodEffectElevation);
        fx.FlatIndex = bloodFlat;
        fx.AnimFrame = deferOneRenderTick ? -1 : 0;
        fx.TimerTicks = LevelCombatRules.BloodEffectDurationTicks;

        if (ownerActorSlot >= 0)
            fx.EffectOwnerSlot = ownerActorSlot;

        fx.Flags = LevelEntFlags.Animated | LevelEntFlags.EffectFlat;
        fx.IsFlat = true;
        fx.IsEffectFlat = true;
    }

    /// <summary>Advances all active blood splatter effect flats by one tick and disposes expired flats.</summary>
    public void StepBloodEffects()
    {
        pendingDisposals.Clear();
        var ents = effects.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var fx = ents[i];
            fx.AnimFrame++;
            fx.TimerTicks--;

            if (fx.TimerTicks <= 0)
                pendingDisposals.Add(fx);
        }

        DisposePending();
    }

    /// <summary>Disposes a deactivated or surrendered actor Ent from the level arena.</summary>
    public void DisposeActor(EntMutIdx actor) => arena.TryDispose(actor);

    /// <summary>Disposes all active projectile Ents when the player dies.</summary>
    public void ClearSpellProjectiles()
    {
        pendingDisposals.Clear();
        var list = projectiles.Ents;

        for (var i = 0; i < list.Length; i++)
            pendingDisposals.Add(list[i]);

        DisposePending();
    }

    /// <summary>Resolves the blood splatter flat index for a creature or humanoid target.</summary>
    public int ResolveBloodFlat(int creatureTypeId, bool isCreature)
    {
        if (!isCreature)
            return LevelCombatRules.BloodDefaultSprite;

        var idx = LevelCombatMath.ResolveMonsterTableIndex(creatureTypeId);
        var table = content.Catalog.Tables.Combat.BloodFlatTable;
        return idx < table.Length ? table[idx] : LevelCombatRules.BloodDefaultSprite;
    }

    /// <summary>Resolves the combat level of a monster or humanoid actor.</summary>
    public int ResolveActorLevel(EntMutIdx actor, bool isCreature)
    {
        if (actor.ActorLevel > 0)
            return actor.ActorLevel;

        if (!isCreature)
            return 1;

        var idx = LevelCombatMath.ResolveMonsterTableIndex(actor.CreatureTypeId);
        return content.Catalog.Tables.Combat.MonsterLevels[idx];
    }

    /// <summary>Resolves the signed Agility modifier of a monster or humanoid actor.</summary>
    public int ResolveActorAgilityMod(EntMutIdx actor, bool isCreature)
    {
        if (!isCreature)
        {
            var level = ResolveActorLevel(actor, false);
            return Math.Clamp(128 + level * 6, 0, 255) - 128;
        }

        var idx = LevelCombatMath.ResolveMonsterTableIndex(actor.CreatureTypeId);
        return content.Catalog.Tables.Combat.MonsterAttrs[idx * 8 + (int)PlayerAttribute.Agility] - 128;
    }

    /// <summary>Resolves the raw class byte for a humanoid actor (0 for monsters).</summary>
    public byte ResolveActorClassByte(EntMutIdx actor)
    {
        if ((actor.Flags & LevelEntFlags.Humanoid) == 0)
            return 0;

        var classIdx = actor.NpcClassId & LevelCombatRules.ClassIndexMask;
        var classes = content.Catalog.Characters.Classes;
        return (uint)classIdx < (uint)classes.Count ? classes[classIdx].ClassId : (byte)actor.NpcClassId;
    }

    /// <summary>Resolves the display name for a monster or humanoid actor.</summary>
    public string ResolveActorDisplayName(EntMutIdx actor)
    {
        if ((actor.Flags & LevelEntFlags.Humanoid) != 0)
        {
            var classIdx = actor.NpcClassId & LevelCombatRules.ClassIndexMask;
            var classes = content.Catalog.Characters.Classes;
            return (uint)classIdx < (uint)classes.Count ? classes[classIdx].Name : "foe";
        }

        var names = content.Catalog.Tables.Text.CreatureNames;

        if ((uint)actor.CreatureTypeId < (uint)names.Length && names[actor.CreatureTypeId].Length > 0)
            return names[actor.CreatureTypeId];

        return ArenaCreatureCatalog.GetCreature(actor.CreatureTypeId).Name;
    }

    /// <summary>Computes the XP awarded for defeating <paramref name="target"/>.</summary>
    public uint ComputeActorXpReward(EntMutIdx target, bool isCreature)
    {
        if (target.HasActorIdentity && target.ActorIdentity.XpValue > 0)
            return target.ActorIdentity.XpValue;

        if (!isCreature)
        {
            var rawClass = (byte)target.NpcClassId;
            var groupIdx = rawClass < 6 ? 0 : rawClass < 12 ? 1 : 2;
            var mults = content.Catalog.Tables.Encounters.NpcXpMultipliers;
            var level = (ushort)(byte)Math.Max(1, target.ActorLevel);
            var levelSq = (ushort)(level * level);
            return (ushort)(levelSq * mults[groupIdx]);
        }

        var idx = LevelCombatMath.ResolveMonsterTableIndex(target.CreatureTypeId);
        var combatTables = content.Catalog.Tables.Combat;
        var baseXp = combatTables.MonsterBaseXp[idx];
        var xpPerHp = combatTables.MonsterXpPerHp[idx];
        var bonusXp = (uint)(ushort)(xpPerHp * (ushort)target.MaxHp);
        return baseXp + bonusXp;
    }

    /// <summary>Looks up the normalized 2D forward vector for a 0..511 heading from the loaded trig tables.</summary>
    public (double Fx, double Fy) LookupHeadingVector(int heading)
    {
        var idx = heading & 0x1FF;
        var trig = content.Catalog.TrigTables;
        return (trig.Sine[idx] / 32768.0, trig.Cosine[idx] / 32768.0);
    }

    /// <summary>Computes per-tick arrow velocity in world units from doubled 0..511 heading <paramref name="headingX2"/>.</summary>
    public Vec3i ComputeArrowVelocity(ushort headingX2)
    {
        var idx = (headingX2 >> 1) & 0x01FF;
        var trig = content.Catalog.TrigTables;
        var vx = (trig.Sine[idx] * LevelCombatRules.ArrowStepSpeed) >> 16;
        var vy = (trig.Cosine[idx] * LevelCombatRules.ArrowStepSpeed) >> 16;
        return new(vx, vy, 0);
    }

    private void DisposePending()
    {
        for (var i = 0; i < pendingDisposals.Count; i++)
            arena.TryDispose(pendingDisposals[i]);

        pendingDisposals.Clear();
    }
}
