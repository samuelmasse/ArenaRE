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

        session.State.Flags.CharSheetPointsOffered = false;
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
            sounds.EnqueueAtPlayer("CLANK.VOC", target.Position, 0.80f, LevelSoundQueue.AutoPriority, 4);
            return;
        }

        if (!CanPlayerWeaponHurtTarget(target, isCreature))
        {
            sounds.EnqueueAtPlayer("CLANK.VOC", target.Position, 0.80f, LevelSoundQueue.AutoPriority, 4);
            return;
        }

        sounds.EnqueueAtPlayer("UHIT.VOC", target.Position, 0.95f, LevelSoundQueue.AutoPriority, 9);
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
            person.Position,
            LevelCombatRules.BloodDefaultSprite,
            person.HasActorSlot ? person.ActorSlot : -1,
            isRanged && state.DeferBloodSteppingToRenderer);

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

        sounds.EnqueueSpatial("UHIT.VOC", person.Position, 0.95f, LevelSoundQueue.AutoPriority, 9, 0);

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
            target.HasActorSlot ? target.ActorSlot : -1,
            isRanged && state.DeferBloodSteppingToRenderer);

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

        if (!(isCreature && target.CreatureTypeId is 0x0E or 0x16))
            ClearActiveEffectsOnTarget(target);

        target.Flags |= LevelEntFlags.Dead;
        target.Flags &= ~(LevelEntFlags.Solid | LevelEntFlags.Alerted);

        if (isCreature)
            target.AnimFrame = 0;

        target.AttackCooldown = 0;

        if (target.Position.Z > 0)
            target.Position = new(target.Position.X, target.Position.Y, 0);

        MoveCorpseOffDoor(target);
        UpdateGuardQuestOnCreatureKill(target, isCreature);

        var isRegenerating = target.HasActorMagic
            && (target.ActorMagic.StatusFlags & LevelMagicConstants.StatusFlagDrainsMax) != 0;

        if (isRegenerating && (!isCreature || target.CreatureTypeId != 0x17))
        {
            if (target.MaxHp > 0)
            {
                TryQuestTargetYield(target);
                return;
            }

            ClearActiveEffectsOnTarget(target);
        }

        AwardXp(effects.ComputeActorXpReward(target, isCreature));
        session.State.Flags.PendingFlags |= LevelCombatRules.PendingFlagKillOccurred;
    }

    /// <summary>Checks whether a damaged humanoid quest target yields below half HP for a Stage 4 Fetch quest.</summary>
    public bool TryQuestTargetYield(EntMutIdx target)
    {
        if (!target.IsAlive
            || (target.Flags & (LevelEntFlags.Dead | LevelEntFlags.Surrendered)) != 0
            || (session.State.Flags.PendingFlags & LevelCombatRules.PendingFlagQuestTarget) == 0
            || (target.Flags & LevelEntFlags.Humanoid) == 0
            || (short)(target.MaxHp >> 1) <= (short)target.Hp)
        {
            return false;
        }

        var palaceQuests = new WorldPalaceQuests(
            content, session.Quests, new WorldQuestRolls(content, session.Rng, session.Quests, session.State));
        var yieldResult = palaceQuests.CheckPalaceQuestProgressOnNpcYield(
            (byte)target.NpcClassId,
            (short)target.Hp,
            (short)target.MaxHp,
            (byte)session.Geography.Location.ProvinceIndex,
            true);

        if (!yieldResult.Matched)
            return false;

        session.Player.Hud.HudPortraitDirty = true;
        session.Quests.Slots.SyncSideQuestsView(session.Clock.TotalMinutes, session.ActiveCityData);
        ClearActiveEffectsOnTarget(target);

        var surrenderMessage = FormatSurrenderMessage(yieldResult.SlotIndex, target);
        target.Flags |= LevelEntFlags.Surrendered;
        target.Flags &= ~(LevelEntFlags.Hostile | LevelEntFlags.Solid);
        state.PendingSurrenderMessage = surrenderMessage;
        return true;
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

    private void UpdateGuardQuestOnCreatureKill(EntMutIdx target, bool isCreature)
    {
        if (!isCreature || (session.State.Flags.PendingFlags & LevelCombatRules.PendingFlagQuestTarget) == 0)
            return;

        var palaceQuests = new WorldPalaceQuests(
            content, session.Quests, new WorldQuestRolls(content, session.Rng, session.Quests, session.State));
        var progress = palaceQuests.CheckPalaceQuestProgressOnCreatureKill((byte)target.CreatureTypeId, true);

        if (!progress.Matched)
            return;

        session.State.Flags.PendingFlags =
            (ushort)(session.State.Flags.PendingFlags & ~LevelCombatRules.PendingFlagQuestTarget);
        session.Quests.Slots.SyncSideQuestsView(session.Clock.TotalMinutes, session.ActiveCityData);
    }

    private void ClearActiveEffectsOnTarget(EntMutIdx target)
    {
        var hasRecordId = false;
        ushort recordId = 0;

        if (target.HasActorSlot && target.ActorSlot >= LevelAiRules.MaxTownsfolkSlots)
        {
            recordId = (ushort)((target.ActorSlot - LevelAiRules.MaxTownsfolkSlots) * 0x041E);
            hasRecordId = true;
        }
        else if (target.HasActorMagic)
        {
            recordId = target.ActorMagic.Profile.RecordId;
            hasRecordId = true;
        }

        if (hasRecordId)
        {
            var activeSlots = session.Player.Attributes.ActiveEffects;

            for (var i = 0; i < activeSlots.Length; i++)
            {
                var slot = activeSlots[i];

                if (slot.Identity.IsActive
                    && slot.Target.Offset == recordId
                    && slot.Target.Segment == LevelMagicConstants.CreatureTargetSegment)
                {
                    slot.Clear();
                    session.Player.Hud.HudPortraitDirty = true;
                }
            }
        }

        if (target.HasActorMagic)
            target.ActorMagic.StatusFlags = (ushort)(target.ActorMagic.StatusFlags & 0xFF00);

        target.Flags &= ~(LevelEntFlags.Paralyzed | LevelEntFlags.Silenced | LevelEntFlags.Invisible);
    }

    private string FormatSurrenderMessage(int slotIndex, EntMutIdx target)
    {
        var rawTemplate = content.Catalog.Tables.Domains.LevelSim.CombatAndAi.SurrenderTemplate;

        if (string.IsNullOrEmpty(rawTemplate))
            return $"The {effects.ResolveActorDisplayName(target)} surrenders!";

        var ctx = new TextExpansionContext();
        ctx.Npc.SubjectGender = session.Player.Identity.IsFemale ? SubjectGender.Female : SubjectGender.Male;
        ctx.World.CityRulerSeed = session.Geography.Place.LocationNameSeed != 0
            ? session.Geography.Place.LocationNameSeed
            : session.Geography.Location.LocationSeed;
        ctx.World.ClockTotalMinutes = session.Clock.TotalMinutes;
        var binder = new WorldQuestTextBinder(content, session.Rng, session.Quests, session.TextEngine);
        binder.PopulatePalaceQuestTextContext(ctx, slotIndex, session.Clock.TotalMinutes, null);
        return session.TextEngine.ExpandMacros(rawTemplate, ctx, session.Rng);
    }
}
