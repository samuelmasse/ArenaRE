namespace ArenaRE;

/// <summary>Pure humanoid NPC and city guard armor, weapon, and shield equipment generation rules.</summary>
public static class LevelAiHumanoidEquipRules
{
    private const int NpcArmorQualityTableOffset = 0x5D78;
    private const int CreatureRecordLevelOffset = 6;

    /// <summary>Rolls plain armor, weapon (with magic-weapon proc), and shield equipment for a humanoid NPC.</summary>
    public static HumanoidEquipRoll EquipNpcStats(ExeDataCatalog catalog, byte classByte, int level, ArenaRng rng) =>
        EquipNpcStats(catalog, classByte, level, rng, null);

    /// <summary>Rolls plain armor, weapon, and shield equipment for a humanoid NPC with optional segment-byte lookup.</summary>
    public static HumanoidEquipRoll EquipNpcStats(
        ExeDataCatalog catalog, byte classByte, int level, ArenaRng rng, Func<int, byte>? readCreatureSegByte)
    {
        var classIdx = classByte & 0x1F;
        var (armorRating, armorQuality, armorPieceMask, armorPieceRating) =
            RollNpcArmor(catalog, classIdx, classByte, level, rng, readCreatureSegByte);
        var (weaponType, weaponMinDmg, weaponMaxDmg, dmgBonus) = RollNpcWeapon(catalog, classIdx, rng);
        var (shieldType, shieldRating) = RollNpcShield(catalog, classIdx, weaponType, rng);
        armorRating += shieldRating;

        var equip = new ActorEquipment
        {
            WeaponType = weaponType,
            WeaponMinDmg = weaponMinDmg,
            WeaponMaxDmg = weaponMaxDmg,
            ArmorQuality = armorQuality,
            ArmorPieceMask = armorPieceMask,
            ArmorPieceRating = armorPieceRating,
            ShieldType = shieldType,
            ShieldRating = shieldRating,
        };
        return new(armorRating, dmgBonus, equip);
    }

    /// <summary>Rolls armor, weapon bonus, and shield equipment for a city guard of <paramref name="rank"/>.</summary>
    public static HumanoidEquipRoll EquipGuardStats(ExeDataCatalog catalog, int rank, ArenaRng rng)
    {
        var combat = catalog.Tables.Combat;
        var clampedRank = Math.Clamp(rank, 0, 2);
        var armorPieceRating = (byte)(clampedRank == 0 ? 45 : clampedRank == 1 ? 30 : 15);
        byte armorPieceMask = 0;
        var qualityBonus = clampedRank == 0 ? 15 : clampedRank == 1 ? 10 : 5;
        var armorSum = 0;

        for (var i = 0; i < Math.Min(4, combat.GuardArmor.Length); i++)
        {
            rng.Range(0, 3);

            if (combat.GuardArmor[i] < 7)
                armorPieceMask |= (byte)(1 << combat.GuardArmor[i]);

            armorSum += qualityBonus;
        }

        var baseWep = ArenaCatalogs.GetWeapon(LevelAiRules.GuardWeaponType);
        rng.Range(0, 3);
        var shieldType = (uint)clampedRank < (uint)combat.GuardShields.Length ? combat.GuardShields[clampedRank] : (byte)9;
        var shieldRating = (byte)(shieldType is >= 7 and <= 10
            ? catalog.Tables.Items.ShieldRatings[shieldType - 7]
            : 10);
        var equip = new ActorEquipment
        {
            WeaponType = LevelAiRules.GuardWeaponType,
            WeaponMinDmg = (byte)baseWep.Damage.Min,
            WeaponMaxDmg = (byte)baseWep.Damage.Max,
            ArmorQuality = (byte)clampedRank,
            ArmorPieceMask = armorPieceMask,
            ArmorPieceRating = armorPieceRating,
            ShieldType = shieldType,
            ShieldRating = shieldRating,
        };
        return new(Math.Max(0, armorSum / 4) + shieldRating, 0, equip);
    }

    private static (int ArmorRating, byte ArmorQuality, byte ArmorPieceMask, byte ArmorPieceRating) RollNpcArmor(
        ExeDataCatalog catalog, int classIdx, byte classByte, int level, ArenaRng rng, Func<int, byte>? readCreatureSegByte)
    {
        var classes = catalog.Characters.Classes;

        if (classes[Math.Clamp(classIdx, 0, classes.Count - 1)].MinArmorKind == 3)
            return (0, 2, 0, 0);

        var armorQuality = RollNpcArmorQuality(catalog, classByte, level, rng, readCreatureSegByte);
        var enc = catalog.Tables.Encounters;
        var armorPieceRating = (byte)(armorQuality == 0 ? 45 : armorQuality == 1 ? 30 : 15);
        var qualityBonus = armorQuality == 0 ? 15 : armorQuality == 1 ? 10 : 5;
        byte armorPieceMask = 0;
        var armorRating = 0;

        for (var p = 0; p < Math.Min(4, enc.NpcBaseArmorPieces.Length); p++)
        {
            rng.Next();
            rng.Range(0, 3);

            if (enc.NpcBaseArmorPieces[p] < 7)
                armorPieceMask |= (byte)(1 << enc.NpcBaseArmorPieces[p]);

            armorRating += qualityBonus;
        }

        var threshold = 5;

        for (var extra = 0; extra < Math.Min(3, enc.NpcBonusArmorPieces.Length); extra++)
        {
            if (level < threshold)
                break;

            rng.Next();
            rng.Range(0, 3);

            if (enc.NpcBonusArmorPieces[extra] < 7)
                armorPieceMask |= (byte)(1 << enc.NpcBonusArmorPieces[extra]);

            armorRating += qualityBonus;
            threshold += 5;
        }

        return (Math.Max(0, armorRating / 4), armorQuality, armorPieceMask, armorPieceRating);
    }

    private static (byte WeaponType, byte WeaponMinDmg, byte WeaponMaxDmg, int DmgBonus) RollNpcWeapon(
        ExeDataCatalog catalog, int classIdx, ArenaRng rng)
    {
        byte weaponType = 0;
        byte weaponMinDmg = 0;
        byte weaponMaxDmg = 0;
        var dmgBonus = 0;

        for (var tries = 0; tries < 32; tries++)
        {
            weaponType = RollClassWeaponType(catalog, classIdx, rng);
            var baseWep = ArenaCatalogs.GetWeapon(weaponType);
            weaponMinDmg = (byte)baseWep.Damage.Min;
            weaponMaxDmg = (byte)baseWep.Damage.Max;
            dmgBonus = 0;

            if (rng.Next() % 100 <= 2)
                ApplyNpcMagicWeaponRoll(rng, ref weaponMinDmg, ref weaponMaxDmg, ref dmgBonus);

            if (weaponType != 0 || classIdx == 0)
                break;
        }

        return (weaponType, weaponMinDmg, weaponMaxDmg, dmgBonus);
    }

    private static void ApplyNpcMagicWeaponRoll(
        ArenaRng rng, ref byte weaponMinDmg, ref byte weaponMaxDmg, ref int dmgBonus)
    {
        var qRoll = (byte)rng.Range(1, 11);
        var tier = qRoll < 6 ? 0 : qRoll < 9 ? 1 : 2;

        if (tier == 0 || tier == 2)
        {
            var matRoll = (byte)rng.Range(1, 100);
            var wepMat = 0;

            while (wepMat < 7 && matRoll >= ArenaCatalogs.Materials[wepMat].LootThreshold)
                wepMat++;

            if (wepMat == 0)
                weaponMaxDmg = (byte)((weaponMaxDmg - 2) & 0xFF);
            else
            {
                var rawBonus = (sbyte)ArenaCatalogs.Materials[wepMat].AcBonus;
                var matDmgBonus = (byte)((ushort)(short)rawBonus / 5u);
                weaponMinDmg = (byte)((weaponMinDmg + matDmgBonus) & 0xFF);
                weaponMaxDmg = (byte)((weaponMaxDmg + matDmgBonus) & 0xFF);
                dmgBonus = matDmgBonus;
            }
        }

        if (tier == 1 || tier == 2)
            rng.Range(0, 20);
    }

    private static (byte ShieldType, byte ShieldRating) RollNpcShield(
        ExeDataCatalog catalog, int classIdx, byte weaponType, ArenaRng rng)
    {
        if (catalog.Tables.Items.WeaponHands[weaponType] == 2)
            return (0xFF, 0);

        var allowed = catalog.Characters.Classes[classIdx].AllowedShields;

        if (allowed.Count == 0)
            return (0xFF, 0);

        var pickedShield = allowed[rng.RollExclusive(allowed.Count)];

        if (pickedShield == 0xFF)
            return (0xFF, 0);

        rng.Next();
        rng.Range(0, 3);

        if (pickedShield is >= 7 and <= 10)
            return (pickedShield, catalog.Tables.Items.ShieldRatings[pickedShield - 7]);

        return (0xFF, 0);
    }

    private static byte RollNpcArmorQuality(
        ExeDataCatalog catalog, byte classByte, int level, ArenaRng rng, Func<int, byte>? readCreatureSegByte)
    {
        var quality = 2;
        var effectiveLevel = level;

        if (classByte is 0x10 or 0x11)
            quality--;
        else
        {
            var matchIdx = FindArmorQualityClassIndex(catalog.Tables.Encounters.NpcArmorQualityClasses, classByte);

            if (matchIdx < 0)
                return (byte)quality;

            if (readCreatureSegByte != null)
                effectiveLevel = readCreatureSegByte(NpcArmorQualityTableOffset + matchIdx + CreatureRecordLevelOffset);
        }

        if ((int)(rng.Next() % 100) <= effectiveLevel * 10 && quality > 0)
            quality--;

        return (byte)quality;
    }

    private static int FindArmorQualityClassIndex(byte[] qualityClasses, byte classByte)
    {
        for (var i = 0; i < qualityClasses.Length; i++)
        {
            if (qualityClasses[i] == classByte)
                return i;
        }

        return -1;
    }

    private static byte RollClassWeaponType(ExeDataCatalog catalog, int classIdx, ArenaRng rng)
    {
        if (classIdx == LevelAiRules.ArcherClassIndex)
            return LevelAiRules.ArcherWeaponType;

        var allowed = catalog.Characters.Classes[classIdx].AllowedWeapons;
        return allowed.Count == 0 ? (byte)(rng.RollExclusive(15) + 2) : allowed[rng.RollExclusive(allowed.Count)];
    }
}
