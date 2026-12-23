namespace ArenaRE;

/// <summary>Hydrates default ECS actor components and restores checkpointed combat and flat-source flags.</summary>
public static class LevelAiActorHydrator
{
    /// <summary>Restores checkpointed AI combat flags onto <paramref name="ent"/>.</summary>
    public static void RestoreActorCombatFlags(
        EntMutIdx ent, ExeDataCatalog catalog, bool isAttacking, bool seesPlayer, bool deathSoundPlayed)
    {
        EnsureActorComponents(ent, catalog);
        var flags = ent.ActorFlags & ~(ActorBehaviorFlags.IsBusy
            | ActorBehaviorFlags.IsMirror
            | ActorBehaviorFlags.IsAttacking
            | ActorBehaviorFlags.SeesPlayer
            | ActorBehaviorFlags.DeathSoundPlayed);

        if ((ent.Flags & LevelEntFlags.Busy) != 0)
            flags |= ActorBehaviorFlags.IsBusy;

        if ((ent.Flags & LevelEntFlags.Mirror) != 0)
            flags |= ActorBehaviorFlags.IsMirror;

        if (isAttacking)
            flags |= ActorBehaviorFlags.IsAttacking;

        if (seesPlayer)
            flags |= ActorBehaviorFlags.SeesPlayer;

        if (deathSoundPlayed)
            flags |= ActorBehaviorFlags.DeathSoundPlayed;

        ent.ActorFlags = flags;
        LevelAiRules.SyncActorRenderFlags(ent);
    }

    /// <summary>Restores checkpointed wall-plane flat source metadata onto <paramref name="ent"/>.</summary>
    public static void RestoreActorFlatSource(
        EntMutIdx ent, ExeDataCatalog catalog, byte flatSourceByte, int flatSourceTileKey)
    {
        EnsureActorComponents(ent, catalog);
        var origin = ent.ActorSpawnOrigin;
        origin.FlatSourceByte = flatSourceByte;
        origin.FlatSourceTileKey = flatSourceTileKey;
        ent.ActorSpawnOrigin = origin;
    }

    /// <summary>Ensures <paramref name="ent"/> has initialized AI attribute, equipment, behavior, and origin components.</summary>
    public static void EnsureActorComponents(EntMutIdx ent, ExeDataCatalog catalog)
    {
        if (ent.HasActorAttributes)
            return;

        var attrs = default(ActorAttributes);
        var equip = default(ActorEquipment);
        int[]? innateSpells = null;

        if (ent.Kind == LevelEntKind.Creature)
            HydrateCreatureComponents(ent, catalog, ref attrs, ref equip, ref innateSpells);

        ent.ActorFlags = ActorBehaviorFlags.None;
        ent.ActorIdentity = default;
        ent.ActorAttributes = attrs;
        ent.ActorEquipment = equip;
        ent.ActorBehavior = default;
        ent.ActorSpawnOrigin = default;

        if (innateSpells != null)
            ent.InnateSpells = innateSpells;
    }

    private static void HydrateCreatureComponents(
        EntMutIdx ent,
        ExeDataCatalog catalog,
        ref ActorAttributes attrs,
        ref ActorEquipment equip,
        ref int[]? innateSpells)
    {
        if (ArenaCreatureCatalog.IsMonsterCreatureType(ent.CreatureTypeId))
            HydrateMonsterComponents(ent, catalog, ref attrs, ref innateSpells);
        else if (ArenaCreatureCatalog.IsHumanoidCreatureType(ent.CreatureTypeId))
            HydrateHumanoidComponents(ent, catalog, ref attrs, ref equip);
        else if (ent.CreatureTypeId == ArenaCreatureCatalog.CityGuardCreatureType)
            HydrateCityGuardComponents(ent, ref attrs, ref equip);
    }

    private static void HydrateMonsterComponents(
        EntMutIdx ent, ExeDataCatalog catalog, ref ActorAttributes attrs, ref int[]? innateSpells)
    {
        var tables = catalog.Tables;
        var def = ArenaCreatureCatalog.GetCreatureFromExe(tables, ent.CreatureTypeId);
        var flyerZ = ArenaCreatureRules.GetCreatureFlyerOffset(tables, ent.CreatureTypeId);
        attrs.Speed = def.Attrs.Spd;
        attrs.Strength = def.Attrs.Str;
        attrs.Agility = def.Attrs.Agi;
        attrs.SpellFlags = def.Attrs.SpellFlags;
        innateSpells = def.Traits.SpecialSpells;

        if (flyerZ != 0)
        {
            ent.Flags |= LevelEntFlags.Flying;

            if (ent.Position.Z == 0)
                ent.Position = new(ent.Position.X, ent.Position.Y, flyerZ);
        }

        if (def.Traits.SeeInvisible)
            ent.Flags |= LevelEntFlags.SeeInvisible;

        if (def.Traits.IsUndead)
            ent.Flags |= LevelEntFlags.Undead;

        if ((ent.Flags & LevelEntFlags.Dead) == 0
            && ent.MaxHp > 0
            && ArenaCreatureRules.GetMonsterRegenProfile(ent.CreatureTypeId).ResurrectableOnDeath)
        {
            ent.Flags |= LevelEntFlags.Resurrectable;
        }
    }

    private static void HydrateHumanoidComponents(
        EntMutIdx ent, ExeDataCatalog catalog, ref ActorAttributes attrs, ref ActorEquipment equip)
    {
        var classIdx = ent.CreatureTypeId - ArenaCreatureCatalog.FirstHumanoidCreatureType;
        ent.Flags |= LevelEntFlags.Humanoid;

        if (ent.NpcClassId == 0)
            ent.NpcClassId = catalog.Characters.Classes[Math.Clamp(classIdx, 0, 17)].ClassId;

        attrs.Speed = 128;
        attrs.Strength = 128;
        attrs.Agility = 128;
        equip.WeaponType = classIdx == LevelAiRules.ArcherClassIndex
            ? LevelAiRules.ArcherWeaponType
            : LevelAiRules.GuardWeaponType;
    }

    private static void HydrateCityGuardComponents(
        EntMutIdx ent, ref ActorAttributes attrs, ref ActorEquipment equip)
    {
        ent.Flags |= LevelEntFlags.Guard | LevelEntFlags.Humanoid;

        if (ent.NpcClassId == 0)
            ent.NpcClassId = LevelAiRules.GuardClassByte;

        attrs.Speed = 160;
        attrs.Strength = 176;
        attrs.Agility = 176;
        equip.WeaponType = LevelAiRules.GuardWeaponType;
    }
}
