namespace ArenaRE;

/// <summary>Generates humanoid class opponent stat templates, guard ranks/levels, and pocket gold rolls.</summary>
[Level]
public class LevelAiHumanoidBuilder(AppArenaContent content)
{
    /// <summary>Rolls a full humanoid opponent template (attributes, HP, SP, portrait, XP) from executable tables.</summary>
    public HumanoidTemplate BuildHumanoidTemplate(int classIndex, int requestedLevel, ArenaRng rng, bool applyLevelBoost)
    {
        var (classByte, level) = ResolveClassAndLevel(classIndex, requestedLevel, rng);
        var npcSeed = rng.Seed;
        var sex = (byte)(rng.Next() % 100 < 25 ? 1 : 0);
        var race = (byte)rng.RollExclusive(8);
        var intelRoll = rng.RollCappedDice(20);
        var seedIntel = (byte)((GetRaceBaseAttribute(race, sex, 1) + ArenaRng.ScalePercentTo256Signed(intelRoll)) & 0xFF);
        ConsumeNonSentinelByte(rng);

        var expandRng = ArenaRng.FromSeed(npcSeed);
        var portraitId = (byte)(race * 32 + expandRng.RollExclusive(race == 7 ? 31 : 32));
        var faceIndex = (byte)expandRng.RollExclusive(10);
        expandRng.Seed = npcSeed;

        var attrs = RollNpcBaseAttributes(race, sex, expandRng);
        attrs[1] = seedIntel;
        var (curSp, _) = ComputeNpcSpellPoints(classByte, ArenaRng.Scale256ToPercentSigned(attrs[1]));

        var hitDie = GetClassHitDie(classByte & 0x1F);
        expandRng.RollCappedDice(hitDie);
        var maxHp = LevelAiRules.RollNpcHitPoints(level, hitDie, expandRng);

        if (applyLevelBoost)
        {
            var boostAdd = ArenaRng.ScalePercentTo256Signed(level + 11);

            for (var i = 0; i < 8; i++)
                attrs[i] = (byte)Math.Min(255, attrs[i] + boostAdd);
        }

        var (_, maxSp) = ComputeNpcSpellPoints(classByte, ArenaRng.Scale256ToPercentSigned(attrs[1]));

        if (applyLevelBoost && classByte == LevelAiRules.SorcererClassByte)
            curSp = maxSp >> 1;

        var xpValue = LevelAiRules.ComputeNpcXpValue(classByte, level, content.Catalog.Tables.Encounters.NpcXpMultipliers);
        var stats = new HumanoidTemplateStats(classByte, level, race, sex, portraitId, faceIndex, maxHp, curSp);
        var attrComp = new ActorAttributes
        {
            Strength = attrs[0],
            Intel = attrs[1],
            Willpower = attrs[2],
            Agility = attrs[3],
            Speed = attrs[4],
        };
        return new(stats, attrComp, xpValue);
    }

    private (byte ClassByte, int Level) ResolveClassAndLevel(int classIndex, int requestedLevel, ArenaRng rng)
    {
        var clampedIdx = Math.Clamp(classIndex, 0, ArenaCreatureCatalog.HumanoidClassCount - 1);

        if (requestedLevel <= 0)
        {
            var level = RollNpcLevelTier(rng);
            return (RollNpcClassByte(rng), level);
        }

        return (GetClassByte(clampedIdx), Math.Clamp(requestedLevel, 1, 255));
    }

    /// <summary>Rolls plain armor, weapon (with magic-weapon proc), and shield equipment for a humanoid NPC.</summary>
    public HumanoidEquipRoll EquipNpcStats(byte classByte, int level, ArenaRng rng) =>
        LevelAiHumanoidEquipRules.EquipNpcStats(content.Catalog, classByte, level, rng);

    /// <summary>Rolls plain armor, weapon, and shield equipment for a humanoid NPC with optional segment-byte lookup.</summary>
    public HumanoidEquipRoll EquipNpcStats(byte classByte, int level, ArenaRng rng, Func<int, byte>? readCreatureSegByte) =>
        LevelAiHumanoidEquipRules.EquipNpcStats(content.Catalog, classByte, level, rng, readCreatureSegByte);

    /// <summary>Rolls armor, weapon bonus, and shield equipment for a city guard of <paramref name="rank"/>.</summary>
    public HumanoidEquipRoll EquipGuardStats(int rank, ArenaRng rng) =>
        LevelAiHumanoidEquipRules.EquipGuardStats(content.Catalog, rank, rng);

    /// <summary>Reads the 8 attribute bytes for a city guard from <c>GuardRankStats</c>.</summary>
    public byte[] ReadGuardAttributes(int settlementSize, int rank)
    {
        var attrs = new byte[8];
        var srcOff = Math.Clamp(settlementSize, 0, 2) * 24 + Math.Clamp(rank, 0, 2) * 8;
        content.Catalog.Tables.Combat.GuardRankStats.AsSpan(srcOff, 8).CopyTo(attrs);
        return attrs;
    }

    /// <summary>Rolls a weighted humanoid class byte from the encounter class chance table.</summary>
    public byte RollNpcClassByte(ArenaRng rng)
    {
        var chances = content.Catalog.Tables.Encounters.NpcClassChances;
        var rolled = rng.Next() % 100;
        var cumulative = 0;
        var slot = 0;

        while (slot < chances.Length && slot < ArenaCreatureCatalog.HumanoidClassCount)
        {
            cumulative += chances[slot];

            if (rolled <= cumulative)
                break;

            slot++;
        }

        return GetClassByte(Math.Clamp(slot, 0, ArenaCreatureCatalog.HumanoidClassCount - 1));
    }

    /// <summary>Rolls city guard rank (0..2) from <c>GuardRankChances</c>.</summary>
    public int RollGuardRank(ArenaRng rng)
    {
        var chances = content.Catalog.Tables.Combat.GuardRankChances;
        var roll = rng.Next() % 100;

        for (var rank = 0; rank < chances.Length; rank++)
        {
            if (roll <= chances[rank])
                return rank;
        }

        return Math.Max(0, chances.Length - 1);
    }

    /// <summary>Rolls city guard level for <paramref name="settlementSize"/> and <paramref name="rank"/>.</summary>
    public int RollGuardLevel(int settlementSize, int rank, ArenaRng rng)
    {
        var baseLevels = content.Catalog.Tables.Combat.GuardBaseLevels;
        var clampedSize = Math.Clamp(settlementSize, 0, Math.Max(0, baseLevels.Length - 1));
        var baseLvl = baseLevels[clampedSize] + rank;
        return rng.Range(baseLvl, baseLvl + 3);
    }

    /// <summary>Rolls pocket gold carried by a humanoid NPC based on class archetype.</summary>
    public int RollCreatureGold(byte classByte, ArenaRng rng)
    {
        var chances = content.Catalog.Tables.Encounters.CreatureGoldChances;
        var idx = (classByte & 0x80) != 0 ? 0 : (classByte & 0x20) != 0 ? 2 : 1;
        var threshold = (uint)idx < (uint)chances.Length ? chances[idx] : (byte)50;
        return rng.Range(1, 101) > threshold ? 0 : rng.Range(1, 51);
    }

    /// <summary>Returns the raw class byte for 0..17 <paramref name="classIdx"/>.</summary>
    public byte GetClassByte(int classIdx)
    {
        var classes = content.Catalog.Characters.Classes;
        return classes[Math.Clamp(classIdx, 0, classes.Count - 1)].ClassId;
    }

    /// <summary>Returns the hit die for 0..17 <paramref name="classIdx"/>.</summary>
    public int GetClassHitDie(int classIdx)
    {
        var classes = content.Catalog.Characters.Classes;
        return classes[Math.Clamp(classIdx, 0, classes.Count - 1)].HitDie;
    }

    private int RollNpcLevelTier(ArenaRng rng)
    {
        var table = content.Catalog.Tables.Encounters.NpcLevelChances;
        var rolled = rng.Next() % 100;
        var cumulative = 0;

        for (var tier = 0; tier < table.Length; tier++)
        {
            cumulative += table[tier];

            if (rolled <= cumulative)
                return tier;
        }

        return table.Length;
    }

    private byte GetRaceBaseAttribute(byte race, byte sex, int attrIdx)
    {
        var raceDef = content.Catalog.Characters.Races[race];
        var src = sex != 0 ? raceDef.FemaleBaseAttrs256 : raceDef.MaleBaseAttrs256;
        return src[attrIdx];
    }

    private byte[] RollNpcBaseAttributes(byte race, byte sex, ArenaRng rng)
    {
        var attrs = new byte[8];
        var raceDef = content.Catalog.Characters.Races[race];
        var src = sex != 0 ? raceDef.FemaleBaseAttrs256 : raceDef.MaleBaseAttrs256;

        for (var i = 0; i < 8 && i < src.Length; i++)
            attrs[i] = (byte)((src[i] + ArenaRng.ScalePercentTo256Signed(rng.RollCappedDice(20) + 1)) & 0xFF);

        return attrs;
    }

    private (int Current, int Max) ComputeNpcSpellPoints(byte classByte, int intelPercent) =>
        PlayerXpRules.ComputeStartingSpellPoints(content.Catalog.Characters.Classes[classByte & 0x1F], intelPercent);

    private static void ConsumeNonSentinelByte(ArenaRng rng)
    {
        for (var guard = 0; guard < 256; guard++)
        {
            if ((byte)rng.Next() != 0xFF)
                break;
        }
    }
}
