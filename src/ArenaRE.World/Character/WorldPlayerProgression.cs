namespace ArenaRE;

/// <summary>Experience awards, level-up rolls, attribute allocation, and enchanted-item level-up toggling.</summary>
[World]
public class WorldPlayerProgression(WorldPlayer player)
{
    /// <summary>Evaluates XP against <paramref name="classDef"/>'s curve and advances level if eligible.</summary>
    public LevelUpCheckResult CheckLevelUp(ClassDef classDef)
    {
        uint threshold = classDef.BaseXp;
        var xp = player.Status.Xp;
        var computed = PlayerXpRules.CountXpLevels(xp, 0, ref threshold, WorldPlayer.LowLevelThresholdMul);

        if ((byte)computed >= WorldPlayer.HighLevelTierStart)
        {
            threshold = (threshold * WorldPlayer.HighLevelThresholdMul) >> 4;
            computed = PlayerXpRules.CountXpLevels(
                xp,
                WorldPlayer.HighLevelTierStart,
                ref threshold,
                WorldPlayer.HighLevelThresholdMul);
        }

        var newLevelLow = (byte)(computed & 0xFF);
        var oldLevel = (byte)(player.Identity.Level & 0xFF);

        if (oldLevel >= newLevelLow)
            return new(false, 0, player.Identity.Level, threshold);

        var gained = (byte)(newLevelLow - oldLevel);
        player.Identity.Level = newLevelLow;
        return new(true, gained, newLevelLow, threshold);
    }

    /// <summary>Rolls one level-up HP gain using <c>RollExclusive(HitDie) + 1 + HpMod</c>.</summary>
    public int RollLevelUpHp(ArenaRng rng, ClassDef classDef)
    {
        var rolled = rng.RollExclusive(classDef.HitDie);
        return (ushort)(rolled + 1 + (ushort)(short)player.Vitals.Derived.Vitals.HpMod);
    }

    /// <summary>Runs level-up progression with standard active settings and deferred bonus-point rolling.</summary>
    public LevelUpOutcome ApplyLevelUp(ArenaRng rng, ClassDef classDef) =>
        ApplyLevelUp(rng, classDef, false, false, false);

    /// <summary>Runs full level-up progression (XP threshold check, per-level HP rolls, level-tier stats, optional bonus rolls).</summary>
    public LevelUpOutcome ApplyLevelUp(
        ArenaRng rng,
        ClassDef classDef,
        bool isDisabled,
        bool rollBonusPoints,
        bool isFinale)
    {
        if (isDisabled)
            return new(false, true, 0, player.Identity.Level, 0, 0);

        player.Status.PendingLevelCheck = false;
        var check = CheckLevelUp(classDef);

        if (!check.LeveledUp)
            return new(false, false, 0, player.Identity.Level, 0, 0);

        var totalHpGained = 0;

        for (var i = 0; i < check.LevelsGained; i++)
        {
            var hpGain = RollLevelUpHp(rng, classDef);
            var nextMaxHp = (ushort)((ushort)player.Vitals.MaxHp + (ushort)hpGain);
            player.Vitals.MaxHp = Math.Max(1, (int)nextMaxHp);
            totalHpGained += hpGain;
            player.RecomputeLevelTierStats(classDef);
        }

        var bonusPoints = rollBonusPoints
            ? PlayerXpRules.RollLevelUpBonusPoints(rng, check.LevelsGained, isFinale)
            : 0;
        return new(true, false, check.LevelsGained, player.Identity.Level, totalHpGained, bonusPoints);
    }

    /// <summary>Adds <paramref name="xpDelta"/> to XP with wrapping 32-bit math and flags a pending level check.</summary>
    public void AwardXp(uint xpDelta) => player.Status.AwardXp(xpDelta);

    /// <summary>Adds <paramref name="xpDelta"/> to XP and evaluates level-up readiness for <paramref name="classDef"/>.</summary>
    public XpAwardResult AwardXp(uint xpDelta, ClassDef classDef)
    {
        var prev = player.Status.Xp;
        player.Status.AwardXp(xpDelta);
        var nextThreshold = GetNextLevelXpThreshold(classDef);
        return new(prev, player.Status.Xp, nextThreshold, player.Status.Xp >= nextThreshold);
    }

    /// <summary>Awards quest XP scaled by <c>(Level + 1) * xpPerLevel</c> with a minimum floor of 200.</summary>
    public ushort AwardQuestXp(ushort xpPerLevel) =>
        player.Status.AwardQuestXp(player.Identity.Level, xpPerLevel);

    /// <summary>Returns whether the player is eligible to begin the next Staff of Chaos piece dream quest.</summary>
    public bool CanStartStaffPieceQuest(bool staffQuestActive, int staffPiecesFound) =>
        !staffQuestActive && player.Identity.Level >= 1 && staffPiecesFound < WorldQuests.TotalStaffPieces;

    /// <summary>Computes total XP required to reach the next level.</summary>
    public uint GetNextLevelXpThreshold(ClassDef classDef) =>
        PlayerXpRules.GetNextLevelXpThreshold(classDef, player.Identity.Level);

    /// <summary>Returns whether the player has accumulated enough XP to level up.</summary>
    public bool CanLevelUp(ClassDef classDef) => player.Status.Xp >= GetNextLevelXpThreshold(classDef);

    /// <summary>Temporarily unequips worn enchanted items during level-up allocation, recording affected slots.</summary>
    public void UnequipEnchantedWornItems(List<int> removedSlots)
    {
        removedSlots.Clear();
        var inventory = player.Pack.Inventory;
        var attrs = player.Attributes.Attrs256;

        for (var i = 0; i < inventory.Length; i++)
        {
            var item = inventory[i];

            if (!item.IsOccupied || !item.IsEquipped || !item.IsEnchanted || item.Enchant.TargetAttr == 0xFF)
                continue;

            removedSlots.Add(i);
            item.IsEquipped = false;
            inventory[i] = item;

            if (item.Enchant.TargetAttr < WorldPlayer.AttributeCount && item.Enchant.Payload != 0)
            {
                var delta256 = ArenaRng.ScalePercentTo256Signed(item.Enchant.Payload);
                attrs[item.Enchant.TargetAttr] = (byte)Math.Clamp(attrs[item.Enchant.TargetAttr] - delta256, 0, 255);
            }
        }
    }

    /// <summary>Re-equips worn enchanted items recorded by <see cref="UnequipEnchantedWornItems"/> and refreshes derived stats.</summary>
    public void ReequipEnchantedWornItems(IReadOnlyList<int> removedSlots) =>
        ReequipEnchantedWornItems(removedSlots, null);

    /// <summary>Re-equips worn enchanted items recorded by <see cref="UnequipEnchantedWornItems"/> and refreshes derived stats.</summary>
    public void ReequipEnchantedWornItems(IReadOnlyList<int> removedSlots, ClassDef? classDef)
    {
        var inventory = player.Pack.Inventory;
        var attrs = player.Attributes.Attrs256;

        for (var i = 0; i < removedSlots.Count; i++)
        {
            var slot = removedSlots[i];

            if ((uint)slot >= (uint)inventory.Length)
                continue;

            var item = inventory[slot];

            if (!item.IsOccupied || item.IsEquipped || !item.IsEnchanted || item.Enchant.TargetAttr == 0xFF)
                continue;

            item.IsEquipped = true;
            inventory[slot] = item;

            if (item.Enchant.TargetAttr < WorldPlayer.AttributeCount && item.Enchant.Payload != 0)
            {
                var delta256 = ArenaRng.ScalePercentTo256Signed(item.Enchant.Payload);
                attrs[item.Enchant.TargetAttr] = (byte)Math.Clamp(attrs[item.Enchant.TargetAttr] + delta256, 0, 255);
            }
        }

        player.RecomputeDerived(classDef);
    }

    /// <summary>Applies a percentage delta to current and base <paramref name="attribute"/> and updates derived stats.</summary>
    public EncumbranceCheckResult ApplyAttributeModification(PlayerAttribute attribute, int deltaPercent) =>
        ApplyAttributeModification(attribute, deltaPercent, null, true);

    /// <summary>Applies a percentage delta to <paramref name="attribute"/>, recomputes derived stats, and updates encumbrance.</summary>
    public EncumbranceCheckResult ApplyAttributeModification(
        PlayerAttribute attribute,
        int deltaPercent,
        ClassDef? classDef,
        bool modifyBase)
    {
        var idx = (int)attribute;
        var attrs = player.Attributes.Attrs256;
        var curPct = ArenaRng.Attr256ToPercent(attrs[idx]);
        attrs[idx] = ArenaRng.AttrPercentTo256(Math.Clamp(curPct + deltaPercent, 0, 100));

        if (modifyBase)
        {
            var baseAttrs = player.Attributes.BaseAttrs256;
            var basePct = ArenaRng.Attr256ToPercent(baseAttrs[idx]);
            baseAttrs[idx] = ArenaRng.AttrPercentTo256(Math.Clamp(basePct + deltaPercent, 0, 100));
        }

        player.RecomputeDerived(classDef);
        return player.ComputeEncumbranceByte();
    }

    /// <summary>Commits finalized level-up base attribute percentages while preserving current SP and fatigue.</summary>
    public void ApplyLevelUpAttributeSpend(ReadOnlySpan<int> newBasePercentAttrs) =>
        ApplyLevelUpAttributeSpend(newBasePercentAttrs, null);

    /// <summary>Commits finalized level-up base attribute percentages while preserving SP and re-equipping gear.</summary>
    public void ApplyLevelUpAttributeSpend(ReadOnlySpan<int> newBasePercentAttrs, ClassDef? classDef)
    {
        var savedSp = player.Vitals.Sp;
        var savedFatigue = player.Vitals.Fatigue;

        if (player.Attributes.AreAllBaseAttributesMaxed())
        {
            player.Vitals.Hp = player.Vitals.MaxHp;
            player.Vitals.SetFatigueRaw(savedFatigue);
            player.Vitals.Sp = savedSp;
            return;
        }

        var wornEnchanted = new List<int>();
        UnequipEnchantedWornItems(wornEnchanted);

        var count = Math.Min(WorldPlayer.AttributeCount, newBasePercentAttrs.Length);
        var attrs = player.Attributes.Attrs256;
        var baseAttrs = player.Attributes.BaseAttrs256;

        for (var i = 0; i < count; i++)
        {
            var v256 = ArenaRng.AttrPercentTo256(Math.Clamp(newBasePercentAttrs[i], 0, 100));
            baseAttrs[i] = v256;
            attrs[i] = v256;
        }

        ReequipEnchantedWornItems(wornEnchanted, classDef);
        player.ComputeEncumbranceByte();
        player.Vitals.Fatigue = savedFatigue;
        player.Vitals.Sp = savedSp;
    }
}
