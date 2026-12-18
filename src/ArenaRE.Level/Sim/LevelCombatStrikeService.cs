namespace ArenaRE;

/// <summary>Resolves player melee/ranged strikes, townsfolk murder, artifact procs, surrender, and actor death/XP.</summary>
[Level]
public class LevelCombatStrikeService(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelSoundQueue sounds,
    LevelCombatState state,
    LevelCombatEffects effects,
    LevelCombatDamageRoller roller)
{
    /// <summary>Resolves a player melee or ranged attack hitting <paramref name="target"/>.</summary>
    public void ResolvePlayerHitActor(EntMutIdx target, bool isRanged)
    {
        if (!target.IsAlive || (target.Flags & LevelEntFlags.Dead) != 0)
            return;

        if (target.Kind == LevelEntKind.Townsfolk)
        {
            StrikePerson(target, isRanged);
            return;
        }

        var player = session.Player;
        var isCreature = (target.Flags & LevelEntFlags.Humanoid) == 0;
        var hitLoc = roller.RollHitLocation();
        var (defMod, defArmorAt) = ResolveTargetDefense(target, isCreature, hitLoc);

        var hitRoll = roller.RollToHit(
            player.Identity.Level,
            effects.ResolveActorLevel(target, isCreature),
            player.Vitals.Derived.Combat.LuckMod,
            50,
            player.Vitals.Derived.Combat.AttackMod,
            defMod,
            defArmorAt,
            false,
            player.Identity.RaceIndex,
            isCreature,
            effects.ResolveActorClassByte(target),
            hitLoc);

        if (!hitRoll.Hit)
        {
            sounds.EnqueueSpatial("NHIT.VOC", target.Position, 0.80f, LevelSoundQueue.AutoPriority, 4, 0);
            return;
        }

        if (!CanPlayerWeaponHurtTarget(target, isCreature))
        {
            sounds.EnqueueSpatial("CLANK.VOC", target.Position, 0.90f);
            motor.ShowMessage("This creature is unaffected by your weapon!", 45);
            return;
        }

        sounds.EnqueueSpatial(
            isRanged ? "ARROWHT.VOC" : "EHIT.VOC", target.Position, 0.95f, LevelSoundQueue.AutoPriority, isRanged ? 8 : 9, 0);
        ApplyDamageToCreature(target, isRanged);
    }

    /// <summary>Kills a townsfolk Ent, awards pocket gold on melee, and alerts guards if witnessed.</summary>
    public void StrikePerson(EntMutIdx person, bool isRanged)
    {
        person.Hp = 0;
        person.Flags |= LevelEntFlags.Dead;
        person.Flags &= ~(LevelEntFlags.Solid | LevelEntFlags.Hostile);
        person.AnimFrame = 0xFF;
        person.LootBagIndex = -1;

        effects.SpawnBloodEffect(
            person.Position, LevelCombatRules.BloodDefaultSprite, person.HasActorSlot ? person.ActorSlot : -1);
        sounds.EnqueueSpatial((person.Flags & LevelEntFlags.Female) != 0 ? "FDIE.VOC" : "MDIE.VOC", person.Position, 0.95f);

        string? goldBanner = null;

        if (!isRanged)
        {
            var gold = (ushort)(session.Rng.Range(0, 4) + 1);
            session.Player.Status.Gold += gold;
            var fmt = content.Catalog.Tables.Domains.LevelSim.CombatAndAi.CombatTriggers.GoldLootFormat;
            goldBanner = LevelLootRules.FormatSingleUintPrintf(fmt, gold);
        }

        if (LevelCombatMath.CheckCrimeSeen(session.Player.Identity.Level, session.Rng))
            state.ScheduleGuardAlert();

        sounds.EnqueueSpatial(isRanged ? "ARROWHT.VOC" : "EHIT.VOC", person.Position, 0.95f);

        if (!isRanged && !string.IsNullOrEmpty(goldBanner))
            motor.ShowMessage(goldBanner, LevelCombatRules.GoldBannerTicks);
    }

    /// <summary>Rolls full player strike damage (blood, crit, weapon/fist, wear, skeleton halving, artifact procs).</summary>
    public int ApplyDamageToCreature(EntMutIdx target, bool isRanged)
    {
        if (!target.IsAlive || (target.Flags & LevelEntFlags.Dead) != 0)
            return 0;

        var player = session.Player;
        var isCreature = (target.Flags & LevelEntFlags.Humanoid) == 0;
        effects.SpawnBloodEffect(
            target.Position,
            effects.ResolveBloodFlat(target.CreatureTypeId, isCreature),
            target.HasActorSlot ? target.ActorSlot : -1);

        var missileCountdown = LevelCombatInventoryRules.FindEquippedMissileCountdown(
            player.Pack.Inventory, content.Catalog.Tables.Combat.MissileWeaponTypes);
        var critMult = roller.RollCriticalMultiplier(player.Identity.ClassByte, player.Identity.Level, true, missileCountdown);
        var dmgResult = roller.RollWeaponDamage(critMult, target.CreatureTypeId, isCreature, false);
        var afterSkeleton = LevelCombatMath.ApplySkeletonDamageHalving(
            dmgResult.Damage, target.CreatureTypeId, isCreature, state.Telemetry.ActiveWeaponClass);
        var finalDamage = ApplyWeaponEnchantments(target, isCreature, afterSkeleton);

        return CommitDamageToCreature(target, (short)finalDamage, finalDamage);
    }

    /// <summary>Applies an explicit raw damage amount to <paramref name="target"/> with blood, surrender, and death handling.</summary>
    public int ApplyDamageToCreature(EntMutIdx target, int rawDamage)
    {
        if (!target.IsAlive || (target.Flags & LevelEntFlags.Dead) != 0)
            return 0;

        var isCreature = (target.Flags & LevelEntFlags.Humanoid) == 0;
        effects.SpawnBloodEffect(
            target.Position,
            effects.ResolveBloodFlat(target.CreatureTypeId, isCreature),
            target.HasActorSlot ? target.ActorSlot : -1);
        var wordDmg = (ushort)Math.Clamp(rawDamage, short.MinValue, short.MaxValue);
        return CommitDamageToCreature(target, rawDamage, wordDmg);
    }

    /// <summary>Kills an actor defeated by magic, keeping its corpse alive for death animation and looting.</summary>
    public void KillActor(EntMutIdx target)
    {
        if ((target.Flags & LevelEntFlags.Dead) != 0)
            return;

        var isCreature = (target.Flags & LevelEntFlags.Humanoid) == 0;
        target.Flags |= LevelEntFlags.Dead;
        target.Flags &= ~(LevelEntFlags.Solid | LevelEntFlags.Alerted);

        if (isCreature)
            target.AnimFrame = 0;

        target.AttackCooldown = 0;

        if (target.Position.Z > 0)
            target.Position = new(target.Position.X, target.Position.Y, 0);

        MoveCorpseOffDoor(target);
        AwardXp(effects.ComputeActorXpReward(target, isCreature));
        session.State.Flags.PendingFlags |= LevelCombatRules.PendingFlagKillOccurred;
    }

    /// <summary>Awards <paramref name="xp"/> and marks deferred level-up checking on the next rest or minute tick.</summary>
    public void AwardXp(uint xp)
    {
        session.Player.Status.AwardXp(xp);
        session.State.Flags.PendingFlags |= LevelClockAndRestSystem.PendingFlagLevelCheck;
    }

    /// <summary>Shifts a fallen corpse off a door tile along X if a wall lies north, else along Y.</summary>
    public void MoveCorpseOffDoor(EntMutIdx ent)
    {
        var tx = ent.Position.X >> 7;
        var ty = ent.Position.Y >> 7;

        if (!grid.InBounds(tx, ty) || (grid.GetWall(tx, ty) >> 12) != 0x0B)
            return;

        var northWall = grid.InBounds(tx, ty - 1) ? grid.GetWall(tx, ty - 1) : (ushort)0;

        if (northWall != 0)
        {
            var x = ent.Position.X;
            var shiftedX = (x & 0x7F) >= 0x40 ? (x & ~0x7F) + 0xC0 : (x & ~0x7F) - 0x40;
            ent.Position = new(shiftedX, ent.Position.Y, ent.Position.Z);
            return;
        }

        var y = ent.Position.Y;
        var shiftedY = (y & 0x7F) >= 0x40 ? (y & ~0x7F) + 0xC0 : (y & ~0x7F) - 0x40;
        ent.Position = new(ent.Position.X, shiftedY, ent.Position.Z);
    }

    private (int DefMod, int DefArmorAt) ResolveTargetDefense(EntMutIdx target, bool isCreature, int hitLoc)
    {
        if (!isCreature
            && LevelActorRules.TryResolveHumanoidDefense(
                target, hitLoc, content.Catalog.Tables.Combat.ShieldCoverageMasks, out var resolvedAgiMod, out var resolvedArmorAt))
        {
            return (resolvedAgiMod, resolvedArmorAt);
        }

        return (effects.ResolveActorAgilityMod(target, isCreature), isCreature ? 0 : Math.Max(0, target.ArmorRating));
    }

    private bool CanPlayerWeaponHurtTarget(EntMutIdx target, bool isCreature)
    {
        var wep = session.Player.Pack.GetEquippedWeapon();
        var golemCheck = LevelCombatMath.CheckGolemMaterial(target.CreatureTypeId, isCreature, wep);

        if (golemCheck.CanHurt)
            return true;

        if (golemCheck.Detail != -1)
            return false;

        var highCheck = LevelCombatMath.CheckHighCreatureMaterial(
            target.CreatureTypeId, isCreature, wep, content.Catalog.Tables.Combat.MaterialNeededTable);
        return highCheck.CanHurt || highCheck.Detail == -1;
    }

    private ushort ApplyWeaponEnchantments(EntMutIdx target, bool targetIsCreature, ushort damage)
    {
        var inv = session.Player.Pack.Inventory;

        if (LevelCombatInventoryRules.FindEquippedRawType(inv, LevelCombatRules.ArtifactAurielsBow) >= 0)
            return (ushort)(damage * 3u);

        var drainSlot = LevelCombatInventoryRules.FindEquippedRawType(inv, LevelCombatRules.ArtifactVolendrung);

        if (drainSlot < 0)
            return damage;

        var immune = !targetIsCreature && effects.ResolveActorClassByte(target) == LevelCombatRules.ClassKnight;

        if (!immune && (byte)roller.RollPercent() < session.Player.Vitals.Derived.Tiers.TierC)
        {
            target.Flags |= LevelEntFlags.Paralyzed;
            ref var item = ref inv[drainSlot];
            var newHealth = (ushort)(item.Durability.Condition - LevelCombatRules.VolendrungProcWear);
            item.Durability.Condition = newHealth;

            if ((short)newHealth <= 0)
                roller.HandlePlayerItemBroken(drainSlot);
        }

        return (ushort)(damage * 3u);
    }

    private int CommitDamageToCreature(EntMutIdx target, int signedDamage, ushort wordDamage)
    {
        target.Hp -= signedDamage;
        ApplyVampiricHeal(wordDamage);
        EvaluateKillCheck(target);
        state.Cooldowns.AttackCooldownTicks = LevelCombatRules.AttackCooldownFrames;
        return signedDamage;
    }

    private void ApplyVampiricHeal(ushort damage)
    {
        var player = session.Player;

        if (LevelCombatInventoryRules.FindEquippedRawType(player.Pack.Inventory, LevelCombatRules.ArtifactEbonyBlade) < 0)
            return;

        var heal = (short)damage >> 1;
        player.Vitals.Hp = Math.Min(player.Vitals.MaxHp, player.Vitals.Hp + heal);
    }

    private void EvaluateKillCheck(EntMutIdx target)
    {
        if ((session.Player.Status.TimedSpellFlags & LevelCombatRules.TimedFlagEndCheckBit) != 0)
        {
            session.Player.Status.TimedSpellFlags =
                (ushort)(session.Player.Status.TimedSpellFlags & ~LevelCombatRules.TimedFlagEndCheckBit);
        }

        if (target.Hp > 0)
        {
            TryQuestTargetYield(target);
            return;
        }

        if (TryQuestTargetYield(target))
            return;

        KillActor(target);
    }

    private bool TryQuestTargetYield(EntMutIdx target)
    {
        if ((session.State.Flags.PendingFlags & LevelCombatRules.PendingFlagQuestTarget) == 0
            || (target.Flags & LevelEntFlags.Humanoid) == 0
            || (target.MaxHp >> 1) <= target.Hp)
        {
            return false;
        }

        target.Flags |= LevelEntFlags.Surrendered;
        target.Flags &= ~LevelEntFlags.Hostile;
        session.State.Flags.PendingFlags =
            (ushort)(session.State.Flags.PendingFlags & ~LevelCombatRules.PendingFlagQuestTarget);
        motor.ShowMessage($"The {effects.ResolveActorDisplayName(target)} surrenders!", 60);
        return true;
    }
}
