namespace ArenaRE;

/// <summary>Rolls hit locations, to-hit checks, critical multipliers, and player or enemy strike damage.</summary>
[Level]
public class LevelCombatDamageRoller(
    AppArenaContent content,
    WorldSession session,
    LevelPlayerMotor motor,
    LevelCombatState state,
    LevelCombatEffects effects,
    LevelCombatItemWear itemWear)
{
    /// <summary>Rolls a percentage <c>rng.Next() % 100</c> in <c>[0, 99]</c>.</summary>
    public ushort RollPercent() => (ushort)(session.Rng.Next() % 100u);

    /// <summary>Rolls a body hit location in <c>0..6</c> from the hit location table.</summary>
    public int RollHitLocation()
    {
        var roll = (byte)(session.Rng.RollExclusive(20) & 0xFF);
        var table = content.Catalog.Tables.Combat.HitLocationTable;
        var loc = 0;

        while (loc < 7 && roll > table[loc])
            loc++;

        return Math.Min(loc, WorldPlayer.HitLocationCount - 1);
    }

    /// <summary>Refreshes and returns the player's cached 0..9 weapon animation and damage class.</summary>
    public byte UpdateWeaponClass()
    {
        var cls = LevelCombatInventoryRules.ComputeWeaponClass(session.Player.Pack.Inventory);
        state.Telemetry.ActiveWeaponClass = cls;
        return cls;
    }

    /// <summary>Evaluates and rolls 0..255 to-hit including blessing bonus, Monk/Acrobat scaling, and level floor.</summary>
    public CombatHitRollResult RollToHit(
        int attLevel,
        int defLevel,
        int attLuckMod,
        int defLuckMod,
        int attAttackMod,
        int defDefenceMod,
        int defArmorAt,
        bool attIsCreature,
        int attRaceIndex,
        bool defIsCreature,
        byte defClassByte,
        int hitLocation)
    {
        state.Telemetry.LastHitLocation = hitLocation;
        var chance = LevelCombatMath.ComputeHitChance(
            attLevel, defLevel, attLuckMod, defLuckMod, attAttackMod, defDefenceMod, defArmorAt, attIsCreature, attRaceIndex);
        var roll = (ushort)session.Rng.RollExclusive(0x0100);

        if (!defIsCreature)
        {
            var boosted = (ushort)(chance + (ushort)session.Player.Status.BlessingBonus);
            chance = boosted;

            if (defClassByte is LevelCombatRules.ClassMonk or LevelCombatRules.ClassAcrobat)
            {
                var scaled = (byte)((ushort)(boosted * 8u) >> 8);
                var levelFactor = (byte)((byte)defLevel + 1u);
                chance = (ushort)(scaled * levelFactor);
            }
        }

        var playerLevel = (ushort)(byte)session.Player.Identity.Level;
        var floorChance = (ushort)(((playerLevel << 8) / 100u) + 0x0033u);

        if ((short)chance < (short)floorChance)
            chance = floorChance;

        state.Telemetry.LastHitChance = chance;
        return new((short)roll < (short)chance, roll, chance, hitLocation);
    }

    /// <summary>Rolls the critical strike multiplier (3 on crit, else 1) for player or humanoid attacks.</summary>
    public ushort RollCriticalMultiplier(
        byte attackerClassByte, int attackerLevel, bool attackerIsPlayer, int? missileCountdown)
    {
        if ((attackerClassByte & LevelCombatRules.ClassCanCritMask) == 0)
            return 1;

        var effectiveLevel = (ushort)(byte)attackerLevel;
        ushort multiplier = 1;
        var classIndex = (byte)(attackerClassByte & LevelCombatRules.ClassIndexMask);
        var isArcher = classIndex > LevelCombatRules.ClassIndexThief && attackerClassByte == LevelCombatRules.ClassArcher;

        if (classIndex == LevelCombatRules.ClassIndexThief)
            multiplier = 2;
        else if (isArcher)
        {
            if (!missileCountdown.HasValue)
                return 1;

            multiplier = 3;
            effectiveLevel = (ushort)missileCountdown.Value;
        }
        else if (classIndex > LevelCombatRules.ClassIndexThief && attackerClassByte == LevelCombatRules.ClassAssassin)
            multiplier = 3;

        if (!isArcher)
        {
            if (missileCountdown.HasValue)
                return 1;

            if (attackerClassByte == LevelCombatRules.ClassMonk)
            {
                multiplier = 3;
                effectiveLevel = (ushort)(effectiveLevel >> 1);
            }
        }

        var critChance = (ushort)(multiplier * effectiveLevel);

        if (RollPercent() >= critChance)
            return 1;

        if (attackerIsPlayer)
            ShowCriticalMessage();

        return 3;
    }

    /// <summary>Resolves bare-handed or gauntlet damage range from the fist damage table.</summary>
    public CombatFistDamageRange ResolveFistDamageRange()
    {
        var inv = session.Player.Pack.Inventory;
        var gauntletSlot = LevelCombatInventoryRules.FindEquippedSlot(inv, 1, InventoryItem.DosCategoryArmor);
        var tableOffset = gauntletSlot >= 0 ? Math.Clamp((int)inv[gauntletSlot].ArmorKind, 0, 2) * 2 : 2;
        var table = content.Catalog.Tables.Combat.FistDamageTable;
        return new(table[tableOffset], table[tableOffset + 1], gauntletSlot);
    }

    /// <summary>Rolls player melee or bashing weapon/fist damage with racial/Ranger bonuses and equipment wear.</summary>
    public CombatWeaponDamageResult RollWeaponDamage(
        ushort critMultiplier, int targetCreatureTypeId, bool targetIsCreature, bool isBashing)
    {
        var player = session.Player;
        var inv = player.Pack.Inventory;
        var weaponSlot = LevelCombatInventoryRules.FindEquippedWeaponSlot(inv);
        var (minDamage, maxDamage) = ResolvePlayerWeaponBounds(inv, weaponSlot);
        var rolled = maxDamage > minDamage ? session.Rng.Range(minDamage, maxDamage) : (ushort)minDamage;
        var total = rolled;

        if (weaponSlot >= 0)
            total = (ushort)(total + ComputeRacialWeaponDamageBonus());

        total = (ushort)((ushort)(total + (ushort)(short)player.Vitals.Derived.Combat.DamageMod) * critMultiplier);

        if (!isBashing)
        {
            total = LevelCombatMath.ApplyRangerBonus(
                total, player.Identity.ClassByte, player.Identity.Level, targetIsCreature,
                content.Catalog.Tables.Combat.SlayableCreatureIds);
        }

        if (weaponSlot >= 0)
        {
            var (adjusted, broke) = itemWear.ApplyItemWear(weaponSlot, total, targetCreatureTypeId, targetIsCreature, isBashing);
            return new(adjusted, broke, broke ? weaponSlot : -1);
        }

        if (isBashing && RollPercent() >= 20)
            player.Vitals.Hp -= 1;

        return new(total, false, -1);
    }

    /// <summary>Rolls player bashing damage with the bashing flag active.</summary>
    public CombatWeaponDamageResult RollPlayerBashDamage()
    {
        session.State.Flags.PendingFlags |= LevelCombatRules.PendingFlagBashing;
        var result = RollWeaponDamage(1, 0, false, true);
        session.State.Flags.PendingFlags = (ushort)(session.State.Flags.PendingFlags & ~LevelCombatRules.PendingFlagBashing);
        return result;
    }

    /// <summary>Applies equipment wear and breakage to inventory slot <paramref name="slotIndex"/>.</summary>
    public (ushort AdjustedDamage, bool Broke) ApplyItemWear(
        int slotIndex, ushort damage, int targetCreatureTypeId, bool targetIsCreature, bool isBashing) =>
        itemWear.ApplyItemWear(slotIndex, damage, targetCreatureTypeId, targetIsCreature, isBashing);

    /// <summary>Handles an equipment item or artifact reaching zero durability.</summary>
    public void HandlePlayerItemBroken(int slotIndex) => itemWear.HandlePlayerItemBroken(slotIndex);

    /// <summary>Rolls damage dealt by a non-humanoid creature melee strike.</summary>
    public ushort RollCreatureDamage(int creatureTypeId)
    {
        var idx = LevelCombatMath.ResolveMonsterTableIndex(creatureTypeId);
        var ranges = content.Catalog.Tables.Combat.MonsterDamageRanges;
        var minDmg = (int)ranges[idx * 2];
        var maxDmg = (int)ranges[idx * 2 + 1];
        return maxDmg > minDmg ? session.Rng.Range(minDmg, maxDmg) : (ushort)minDmg;
    }

    /// <summary>Rolls damage dealt by a humanoid NPC melee strike.</summary>
    public ushort RollHumanoidNpcDamage(EntMutIdx attacker, in HumanoidStrikeProfile? profile)
    {
        var level = effects.ResolveActorLevel(attacker, false);
        var classByte = effects.ResolveActorClassByte(attacker);
        var missileCountdown = profile.HasValue
            ? LevelCombatInventoryRules.FindMissileCountdown(
                (byte)profile.Value.WeaponType, content.Catalog.Tables.Combat.MissileWeaponTypes)
            : null;
        var critMult = RollCriticalMultiplier(classByte, level, false, missileCountdown);
        var (minDmg, maxDmg, hasMissile, hasExactBounds) = ResolveHumanoidWeaponBounds(level, profile);
        var raceIdx = profile?.RaceIndex ?? 0;
        var racialBonus = raceIdx switch
        {
            LevelCombatRules.RaceDarkElf => (ushort)(level / 4),
            LevelCombatRules.RaceRedguard when hasMissile => (ushort)(level / 3),
            LevelCombatRules.RaceWoodElf when !hasMissile => (ushort)(level / 3),
            _ => (ushort)0,
        };

        var rolled = maxDmg > minDmg ? session.Rng.Range(minDmg, maxDmg) : (ushort)minDmg;
        var dmgMod = profile?.DamageMod ?? 0;
        var flatBonus = hasExactBounds ? (ushort)0 : (ushort)(short)attacker.DamageBonus;
        var total = (ushort)((ushort)(rolled + racialBonus + flatBonus + (ushort)(short)dmgMod) * critMult);
        return LevelCombatMath.ApplyRangerBonus(
            total, classByte, level, false, content.Catalog.Tables.Combat.SlayableCreatureIds);
    }

    private (int MinDamage, int MaxDamage) ResolvePlayerWeaponBounds(ReadOnlySpan<InventoryItem> inv, int weaponSlot)
    {
        if (weaponSlot < 0)
        {
            var fist = ResolveFistDamageRange();
            return (fist.MinDamage, fist.MaxDamage);
        }

        var wep = inv[weaponSlot];
        int minDamage = wep.Metrics.RatingOrMinDmg;
        int maxDamage = wep.Metrics.MaxDmgOrSeedHi;

        if (minDamage == 0 && maxDamage == 0)
            return LookupCatalogWeaponDamage(wep);

        return (minDamage, maxDamage);
    }

    private (int MinDmg, int MaxDmg) LookupCatalogWeaponDamage(InventoryItem weapon)
    {
        var baseType = Math.Clamp(weapon.ResolveBaseType(), 0, ArenaCatalogs.Weapons.Count - 1);
        var dmgTable = content.Catalog.Tables.Items.WeaponDamages;
        int minD = dmgTable[baseType * 2];
        int maxD = dmgTable[baseType * 2 + 1];

        if (weapon.Enchant.Material < ArenaCatalogs.Materials.Count)
        {
            var mat = ArenaCatalogs.Materials[weapon.Enchant.Material];

            if (weapon.Enchant.Material == 0)
                maxD = Math.Max(minD, maxD - 2);
            else
            {
                minD += mat.WeaponDmgBonus;
                maxD += mat.WeaponDmgBonus;
            }
        }

        return (Math.Max(1, minD), Math.Max(minD + 1, maxD));
    }

    private static (int MinDmg, int MaxDmg, bool HasMissile, bool HasExactBounds) ResolveHumanoidWeaponBounds(
        int level, in HumanoidStrikeProfile? profile)
    {
        if (profile is { WeaponMinDmg: { } exactMin, WeaponMaxDmg: { } exactMax } p)
            return (exactMin, exactMax, p.WeaponType is 0x01 or 0x10 or 0x11, true);

        if (profile is { } prof && (uint)prof.WeaponType < (uint)ArenaCatalogs.Weapons.Count)
        {
            var wep = ArenaCatalogs.GetWeapon(prof.WeaponType);
            return (wep.Damage.Min, wep.Damage.Max, prof.WeaponType is 0x01 or 0x10 or 0x11, false);
        }

        return (1, Math.Max(4, 4 + level * 2), false, false);
    }

    private ushort ComputeRacialWeaponDamageBonus()
    {
        var player = session.Player;
        var level = (ushort)(byte)player.Identity.Level;

        if (player.Identity.RaceIndex == LevelCombatRules.RaceDarkElf)
            return (ushort)(level / 4u);

        var hasMissile = LevelCombatInventoryRules.FindEquippedMissileCountdown(
            player.Pack.Inventory, content.Catalog.Tables.Combat.MissileWeaponTypes).HasValue;

        if (player.Identity.RaceIndex == LevelCombatRules.RaceRedguard && hasMissile)
            return (ushort)(level / 3u);

        if (player.Identity.RaceIndex == LevelCombatRules.RaceWoodElf && !hasMissile)
            return (ushort)(level / 3u);

        return 0;
    }

    private void ShowCriticalMessage()
    {
        var text = content.Catalog.Tables.Domains.LevelSim.CombatAndAi.CombatTriggers.CritMessage;

        if (text.Length > 0)
            motor.ShowMessage(text, LevelCombatRules.CritBannerTicks);
    }
}
