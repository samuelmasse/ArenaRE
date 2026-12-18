namespace ArenaRE;

/// <summary>Pure combat geometry, to-hit math, material gating, and racial/class damage formulas.</summary>
public static class LevelCombatMath
{
    /// <summary>Computes base 0..256 to-hit chance from level difference, luck difference, and racial bonus.</summary>
    public static ushort ComputeHitBase(
        int attLevel, int defLevel, int attLuckMod, int defLuckMod, bool attIsCreature, int attRaceIndex)
    {
        var levelDiff = (sbyte)(byte)(attLevel - defLevel);
        var scaledDiff = (ushort)ArenaRng.ScalePercentTo256Signed(levelDiff * 5);
        var chance = (ushort)(scaledDiff + 0x0080 + (ushort)(attLuckMod - defLuckMod));

        if (!attIsCreature
            && attRaceIndex is LevelCombatRules.RaceRedguard or LevelCombatRules.RaceDarkElf or LevelCombatRules.RaceWoodElf)
        {
            var racialBonus = (ushort)ArenaRng.ScalePercentTo256Signed((byte)attLevel);
            chance = (ushort)(chance + racialBonus);
        }

        return chance;
    }

    /// <summary>Computes 0..256 to-hit chance after armor and attack/defense modifiers.</summary>
    public static ushort ComputeHitChance(
        int attLevel,
        int defLevel,
        int attLuckMod,
        int defLuckMod,
        int attAttackMod,
        int defDefenceMod,
        int defArmorAt,
        bool attIsCreature,
        int attRaceIndex)
    {
        var hitBase = ComputeHitBase(attLevel, defLevel, attLuckMod, defLuckMod, attIsCreature, attRaceIndex);
        var scaledArmor = (ushort)ArenaRng.ScalePercentTo256Signed((short)defArmorAt);
        return (ushort)((ushort)(hitBase - scaledArmor) + (ushort)(attAttackMod - defDefenceMod));
    }

    /// <summary>Tests whether <paramref name="weapon"/> satisfies Golem material requirements.</summary>
    public static CombatMaterialCheckResult CheckGolemMaterial(int creatureTypeId, bool isCreature, InventoryItem weapon)
    {
        if (!isCreature
            || creatureTypeId < LevelCombatRules.CreatureTypeIceGolem
            || creatureTypeId > LevelCombatRules.CreatureTypeIronGolem)
        {
            return new(false, -1);
        }

        var tier = creatureTypeId - LevelCombatRules.CreatureTypeIceGolem;

        if (!weapon.IsOccupied || !weapon.IsEnchanted)
            return new(false, tier);

        var requiredMaterial = (sbyte)(tier + 3);
        return new((sbyte)weapon.Enchant.Material >= requiredMaterial, tier);
    }

    /// <summary>Tests whether <paramref name="weapon"/> satisfies high-tier creature material requirements.</summary>
    public static CombatMaterialCheckResult CheckHighCreatureMaterial(
        int creatureTypeId, bool isCreature, InventoryItem weapon, byte[] materialNeededTable)
    {
        if (!isCreature || creatureTypeId < LevelCombatRules.CreatureTypeFireDaemon)
            return new(false, -1);

        var tier = creatureTypeId == LevelCombatRules.CreatureTypeJagarTharn
            ? 3
            : creatureTypeId - LevelCombatRules.CreatureTypeFireDaemon;

        if (!weapon.IsOccupied || !weapon.IsEnchanted)
            return new(false, tier);

        if (creatureTypeId == LevelCombatRules.CreatureTypeVampire && weapon.Enchant.Material == 2)
            return new(true, tier);

        var clampedTier = Math.Clamp(tier, 0, materialNeededTable.Length - 1);
        var requiredMaterial = materialNeededTable[clampedTier];
        var canHurt = (sbyte)weapon.Enchant.Material >= (sbyte)requiredMaterial;
        return new(canHurt, requiredMaterial);
    }

    /// <summary>Tests whether <paramref name="creatureTypeId"/> appears in the slayable creature ID table.</summary>
    public static bool IsSlayableCreatureType(int creatureTypeId, byte[] slayableIds)
    {
        for (var i = 0; i < slayableIds.Length; i++)
        {
            if (slayableIds[i] == (byte)creatureTypeId)
                return true;
        }

        return false;
    }

    /// <summary>Halves <paramref name="damage"/> against Skeleton targets when using blade, axe, or bow.</summary>
    public static ushort ApplySkeletonDamageHalving(
        ushort damage, int creatureTypeId, bool isCreature, byte activeWeaponClass)
    {
        if (!isCreature || creatureTypeId != LevelCombatRules.CreatureTypeSkeleton)
            return damage;

        return activeWeaponClass is 1 or 5 or 6 ? (ushort)(damage >> 1) : damage;
    }

    /// <summary>Applies the Ranger low-byte damage bonus preserving the slay-table check on the damage low byte.</summary>
    public static ushort ApplyRangerBonus(
        ushort damage, byte attackerClassByte, int attackerLevel, bool defenderIsCreature, byte[] slayableIds)
    {
        if (attackerClassByte != LevelCombatRules.ClassRanger)
            return damage;

        if (defenderIsCreature && IsSlayableCreatureType((byte)(damage & 0xFF), slayableIds))
            return damage;

        var updatedLow = (byte)(((damage & 0xFF) + (byte)attackerLevel + 1u) & 0xFF);
        return (ushort)((damage & 0xFF00) | updatedLow);
    }

    /// <summary>Tests whether <paramref name="targetPos"/> lies in the rear hemisphere behind an actor.</summary>
    public static bool IsTargetBehindActor(Vec3i actorPos, int actorHeading, Vec3i targetPos)
    {
        var heading = ComputeHeading(actorPos.X, actorPos.Y, targetPos.X, targetPos.Y);
        var diff = (short)(ushort)(heading - (ushort)actorHeading);
        return diff >= 0 ? diff is >= 0x0080 and < 0x0180 : diff is >= -0x017F and <= -0x0080;
    }

    /// <summary>Exact integer 0..511 heading angle from <c>(originX, originY)</c> to <c>(targetX, targetY)</c>.</summary>
    public static ushort ComputeHeading(int originX, int originY, int targetX, int targetY)
    {
        var signedDx = (short)(ushort)(targetX - originX);
        var signedDy = (short)(ushort)(targetY - originY);
        var quadrantFlags = 0;
        var absDx = (ushort)signedDx;

        if (signedDx < 0)
        {
            quadrantFlags |= 1;
            absDx = (ushort)(0u - absDx);
        }

        var absDy = (ushort)signedDy;

        if (signedDy < 0)
        {
            quadrantFlags |= 2;
            absDy = (ushort)(0u - absDy);
        }

        ushort angle = absDx <= absDy
            ? (ushort)((absDx * 64u) / (absDy == 0 ? 1u : absDy))
            : (ushort)(0x007Fu - ((absDy * 64u) / (absDx == 0 ? 1u : absDx)));

        if ((quadrantFlags & 2) != 0)
            angle = (ushort)(0x00FFu - angle);

        if ((quadrantFlags & 1) != 0)
            angle = (ushort)(0x01FFu - angle);

        return angle;
    }

    /// <summary>Octagonal approximate distance <c>(min(dx, dy) &gt;&gt; 2) + max(dx, dy)</c>.</summary>
    public static int ApproxDistance(int x0, int y0, int x1, int y1)
    {
        var dx = Math.Abs(x0 - x1);
        var dy = Math.Abs(y0 - y1);
        return Math.Max(dx, dy) + (Math.Min(dx, dy) >> 2);
    }

    /// <summary>Rolls whether a city crime is witnessed, preserving 16-bit unsigned wrap at level &gt;= 11.</summary>
    public static bool CheckCrimeSeen(int playerLevel, ArenaRng rng)
    {
        var product = (ushort)((byte)playerLevel * 10u);
        var chance = Math.Max((ushort)(100u - product), (ushort)50u);
        return (ushort)(rng.Next() % 100u) < chance;
    }

    /// <summary>Maps a 1-based creature type ID to its 0..23 monster combat table index.</summary>
    public static int ResolveMonsterTableIndex(int creatureTypeId) =>
        creatureTypeId == LevelCombatRules.CreatureTypeJagarTharn ? 23 : Math.Clamp(creatureTypeId - 1, 0, 23);

    /// <summary>Returns the absolute value of a signed 16-bit word encoded in <paramref name="rawValue"/>.</summary>
    public static ushort AbsSigned16(ushort rawValue) => (short)rawValue < 0 ? (ushort)(0u - rawValue) : rawValue;

    /// <summary>Returns the world-space center of tile (<paramref name="tx"/>, <paramref name="ty"/>) at torso height.</summary>
    public static Vec3i TileCenter(int tx, int ty) => new(tx * 128 + 64, ty * 128 + 64, 48);
}
