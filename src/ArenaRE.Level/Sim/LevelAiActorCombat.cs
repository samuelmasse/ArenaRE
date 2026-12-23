namespace ArenaRE;

/// <summary>Executes hostile actor melee blows, archer arrows, spellcasting, creature auras, and ambient sounds.</summary>
[Level]
public class LevelAiActorCombat(
    AppArenaContent content,
    WorldSession session,
    LevelPlayerMotor motor,
    LevelEntArena arena,
    LevelCombatSystem combat,
    LevelMagicSystem magic,
    LevelSoundQueue sounds)
{
    /// <summary>Delivers a monster or humanoid melee blow onto the player.</summary>
    public void DeliverActorBlow(EntMutIdx attacker)
    {
        if (session.Player.IsDead)
            return;

        if ((attacker.Flags & LevelEntFlags.Humanoid) == 0)
        {
            combat.ResolveCreatureStrikePlayer(attacker);
            return;
        }

        var attrs = attacker.ActorAttributes;
        var combatStr = attrs.CombatStrength != 0 ? attrs.CombatStrength : attrs.Strength;
        var combatAgi = attrs.CombatAgility != 0 ? attrs.CombatAgility : attrs.Agility;
        var id = attacker.ActorIdentity;
        var equip = attacker.ActorEquipment;
        var profile = new HumanoidStrikeProfile(
            combatAgi - 128,
            id.RaceIndex,
            (combatStr - 128 + 6) / 13,
            equip.WeaponType,
            equip.WeaponMinDmg > 0 ? equip.WeaponMinDmg : null,
            equip.WeaponMaxDmg > 0 ? equip.WeaponMaxDmg : null);
        combat.ResolveCreatureStrikePlayer(attacker, profile);
    }

    /// <summary>Fires a hostile archer arrow projectile aimed toward the player camera.</summary>
    public void FireHostileArrow(EntMutIdx archer)
    {
        sounds.EnqueueSpatial("ARROWFR.VOC", archer.Position, 0.90f);
        var dx = motor.CameraPosition.X - archer.Position.X;
        var dy = motor.CameraPosition.Y - archer.Position.Y;
        var len = Math.Max(1.0, Math.Sqrt((double)dx * dx + (double)dy * dy));
        var proj = arena.Alloc();
        proj.Kind = LevelEntKind.Projectile;
        proj.Position = new(archer.Position.X, archer.Position.Y, 44);
        proj.Velocity = new((int)((dx / len) * 96.0), (int)((dy / len) * 96.0), 0);
        proj.Heading = archer.Heading;
        proj.SpellId = -1;
        proj.DamageBonus = archer.DamageBonus;
        proj.ActorLevel = archer.ActorLevel;
        proj.AnimTimer = 28;
        proj.Flags = LevelEntFlags.Hostile;
        proj.IsProjectile = true;
    }

    /// <summary>Casts <paramref name="spellId"/> for hostile actor <paramref name="caster"/>.</summary>
    public void DispatchActorSpell(EntMutIdx caster, int spellId)
    {
        if (magic.TryActorCastSpell(caster, spellId, out var isSelfCast))
        {
            if (isSelfCast)
            {
                var slot = caster.HasActorSlot ? caster.ActorSlot : -1;
                combat.SpawnActorEffect(caster.Position, LevelCombatRules.SpellCastSparkleSprite, slot);
            }

            return;
        }

        sounds.EnqueueSpatial("SLOWBALL.VOC", caster.Position, 0.90f);
        var dx = motor.CameraPosition.X - caster.Position.X;
        var dy = motor.CameraPosition.Y - caster.Position.Y;
        var len = Math.Max(1.0, Math.Sqrt((double)dx * dx + (double)dy * dy));
        var proj = arena.Alloc();
        proj.Kind = LevelEntKind.Projectile;
        proj.Position = new(caster.Position.X, caster.Position.Y, 48);
        proj.Velocity = new((int)((dx / len) * 90.0), (int)((dy / len) * 90.0), 0);
        proj.Heading = caster.Heading;
        proj.SpellId = spellId;
        proj.ActorLevel = caster.ActorLevel;
        proj.AnimTimer = 28;
        proj.LightRadius = 400;
        proj.Flags = LevelEntFlags.Hostile | LevelEntFlags.EmitsLight;
        proj.IsProjectile = true;
    }

    /// <summary>Picks an affordable spell from the NPC spell table for humanoid caster <paramref name="ent"/>.</summary>
    public PickedNpcSpell PickNpcSpell(EntMutIdx ent)
    {
        if ((ent.NpcClassId & 0x20) == 0)
            return default;

        var levelDivisor = Math.Max(1, ent.ActorLevel + 1);

        if (ent.SpellPoints < LevelAiRules.NpcSpellCostDivisorBase / levelDivisor)
            return default;

        var spellList = content.Catalog.Tables.Domains.LevelSim.CombatAndAi.NpcSpellList;

        if (!HasAffordableSpell(ent.SpellPoints, levelDivisor, spellList))
            return default;

        var rng = session.Rng;
        var savedSeed = rng.Seed;
        var power = 1u;
        var stepCount = 0u;

        while (true)
        {
            var spellId = spellList[rng.Range(0, spellList.Length)];
            var cost = GetSpellCost(spellId) / levelDivisor;

            if (ent.SpellPoints >= cost)
                return new(true, spellId, cost);

            stepCount++;

            if (rng.Seed == savedSeed)
                return default;

            if (stepCount == power)
            {
                savedSeed = rng.Seed;
                power <<= 1;
                stepCount = 0;
            }
        }
    }

    /// <summary>Resolves and caches innate spells for monster <paramref name="ent"/>.</summary>
    public int[] ResolveInnateSpells(EntMutIdx ent)
    {
        if (ent.HasInnateSpells && ent.InnateSpells != null)
            return ent.InnateSpells;

        var spells = ArenaCreatureRules.GetMonsterInnateSpells(content.Catalog.Tables, ent.CreatureTypeId);
        ent.InnateSpells = spells;
        return spells;
    }

    /// <summary>Plays the creature body-fall death SFX at <paramref name="pos"/>.</summary>
    public void PlayCreatureDeathSound(Vec3i pos) =>
        sounds.EnqueueSpatial("BODYFALL.VOC", pos, 0.92f, LevelSoundQueue.AutoPriority, LevelSoundQueue.CreatureDeathSoundId, 0);

    /// <summary>Rolls ambient creature vocalization when creatures are active nearby.</summary>
    public void MaybePlayNearbyCreatureSound(Vec3i pos, string soundName)
    {
        if (string.IsNullOrEmpty(soundName) || session.Rng.Next() > LevelAiRules.AmbientSoundRollMax)
            return;

        var dist = LevelAiRules.ApproxDist(pos, motor.CameraPosition);
        var vol = Math.Clamp(1.0f - (dist / (float)LevelAiRules.CreatureActiveRadius) * 0.45f, 0.35f, 0.90f);
        sounds.EnqueueSpatial(soundName, pos, vol, LevelSoundQueue.AutoPriority, LevelSoundQueue.CreatureAmbientSoundId, 0);
    }

    /// <summary>Applies per-minute elemental aura damage from nearby alerted monsters onto the player.</summary>
    public void ApplyCreatureAuras(ReadOnlySpan<EntMutIdx> actorList)
    {
        if (session.Player.IsDead)
            return;

        var tables = content.Catalog.Tables;

        for (var i = 0; i < actorList.Length; i++)
        {
            var ent = actorList[i];

            if (!ent.IsAlive || ent.Kind != LevelEntKind.Creature
                || (ent.Flags & (LevelEntFlags.Dead | LevelEntFlags.Humanoid)) != 0
                || (ent.Flags & LevelEntFlags.Alerted) == 0)
            {
                continue;
            }

            if (LevelAiRules.ApproxDist(ent.Position, motor.CameraPosition) > LevelAiRules.CreatureAuraRadius)
                continue;

            if (!ArenaCreatureRules.HasMonsterElementalAura(tables, ent.CreatureTypeId))
                continue;

            var dmg = ApplyElementalResistanceToPlayer(LevelAiRules.AuraBaseDamage, LevelAiRules.AuraElement);

            if (dmg > 0)
                ApplyDamageToPlayer(dmg, ResolveActorDisplayName(ent));
        }
    }

    private int ApplyElementalResistanceToPlayer(int amount, int element)
    {
        var player = session.Player;
        var value = amount - player.Attributes.Attrs256[(int)PlayerAttribute.Willpower] / LevelAiRules.WillpowerDivisor;

        if (value <= 0 || (uint)element >= 5u)
            return Math.Max(0, value);

        var resistThreshold = element switch
        {
            0 => player.Vitals.Derived.Tiers.TierA1,
            1 => player.Vitals.Derived.Tiers.TierA2,
            2 => player.Vitals.Derived.Tiers.TierB,
            3 => player.Vitals.Derived.Tiers.TierA3,
            _ => player.Vitals.Derived.Tiers.TierC,
        };
        var penetrated = session.Rng.Next() % 100 < resistThreshold;

        if (!penetrated)
            value >>= 1;

        var racialResist = (player.Identity.RaceIndex == 2 && element == 1)
            || (player.Identity.RaceIndex == 0 && element == 4);

        if (racialResist)
            return penetrated ? value >> 1 : 0;

        var masks = content.Catalog.Tables.Domains.LevelSim.RestAndVision.ElementFlagMasks;

        if ((player.Status.TimedSpellFlags & masks[element]) != 0)
            value = penetrated ? value >> 1 : 0;

        return Math.Max(0, value);
    }

    private void ApplyDamageToPlayer(int damage, string attackerName)
    {
        var player = session.Player;

        if (player.IsDead || damage <= 0)
            return;

        if (player.Vitals.MagicShield > 0 && (player.Status.StatusFlags & LevelAiRules.PlayerStatusMagicShield) != 0)
        {
            var absorbed = Math.Min(player.Vitals.MagicShield, damage);
            player.Vitals.MagicShield -= absorbed;
            damage -= absorbed;

            if (damage <= 0)
            {
                sounds.Enqueue("CLANK.VOC", 0.85f);
                return;
            }
        }

        player.Vitals.Hp -= damage;
        motor.Feedback.HurtFlashTicks = damage >= 15 ? 6 : 3;

        if (player.Vitals.Hp <= 0)
        {
            player.Status.StatusFlags |= LevelAiRules.PlayerStatusDead;
            player.Hud.HudPortraitDirty = true;
            sounds.Enqueue(player.Identity.IsFemale ? "FDIE.VOC" : "MDIE.VOC", 1.0f);
            motor.ShowMessage($"You have been slain by a {attackerName}!", 120);
            return;
        }

        if (player.Vitals.MaxHp > 0 && player.Vitals.Hp <= player.Vitals.MaxHp / 10)
            player.Hud.HudPortraitDirty = true;

        sounds.Enqueue("EXPLODE.VOC", 0.92f);
    }

    private bool HasAffordableSpell(int spellPoints, int levelDivisor, byte[] spellList)
    {
        for (var i = 0; i < spellList.Length; i++)
        {
            if (spellPoints >= GetSpellCost(spellList[i]) / levelDivisor)
                return true;
        }

        return false;
    }

    private int GetSpellCost(int spellId)
    {
        var def = session.State.Archive.TryGetSpell(spellId);
        return def != null ? Math.Max(1, (int)def.Value.Cost) : 20;
    }

    private string ResolveActorDisplayName(EntMutIdx ent)
    {
        if (ent.CreatureTypeId == ArenaCreatureCatalog.CityGuardCreatureType)
            return "City Guard";

        var names = content.Catalog.Tables.Text.CreatureNames;

        if ((uint)ent.CreatureTypeId < (uint)names.Length && !string.IsNullOrEmpty(names[ent.CreatureTypeId]))
            return names[ent.CreatureTypeId];

        return ArenaCreatureCatalog.IsMonsterCreatureType(ent.CreatureTypeId)
            ? ArenaCreatureCatalog.GetCreature(ent.CreatureTypeId).Name
            : "Opponent";
    }
}
