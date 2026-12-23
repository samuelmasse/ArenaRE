namespace ArenaRE;

/// <summary>Manages level-up and Oghma Infinium attribute bonus point allocation, undo, and enchanted-item re-equipping.</summary>
[World]
public class WorldLevelUpAllocator(
    AppArenaContent content,
    WorldSession session,
    WorldPlayerProgression progression)
{
    private readonly int[] snapshotBasePct = new int[WorldPlayer.AttributeCount];
    private readonly int[] draftBasePct = new int[WorldPlayer.AttributeCount];
    private readonly List<int> removedEnchantSlots = [];
    private LevelUpAllocationState state;

    /// <summary>Gets whether level-up bonus allocation mode is active.</summary>
    public bool InLevelUpMode => state.InLevelUpMode;

    /// <summary>Gets remaining unspent bonus attribute points.</summary>
    public int BonusPoints => state.BonusPoints;

    /// <summary>Starts or extends bonus attribute allocation by <paramref name="bonusPoints"/>.</summary>
    public bool BeginOrAdd(int bonusPoints)
    {
        var p = session.Player;
        var cls = content.Catalog.Characters.Classes[p.Identity.ClassIndex];

        if (!state.InLevelUpMode)
        {
            if (p.Attributes.AreAllBaseAttributesMaxed())
                return false;

            state.SavedSpBeforeLevelUp = p.Vitals.Sp;
            state.SavedFatigueBeforeLevelUp = p.Vitals.Fatigue;
            progression.UnequipEnchantedWornItems(removedEnchantSlots);

            for (var i = 0; i < WorldPlayer.AttributeCount; i++)
            {
                var basePct = ArenaRng.Attr256ToPercent(p.Attributes.BaseAttrs256[i]);
                snapshotBasePct[i] = basePct;
                draftBasePct[i] = basePct;
            }

            var room = PlayerXpRules.ComputeAttributeRoom(draftBasePct);

            if (room == 0)
            {
                progression.ReequipEnchantedWornItems(removedEnchantSlots, cls);
                removedEnchantSlots.Clear();
                return false;
            }

            var clamped = room < 256 && room < bonusPoints ? room : bonusPoints;
            state.BonusPoints = clamped;
            state.RolledBonusPoints = clamped;
            state.InLevelUpMode = true;
            state.SpRefilledByIntelEdit = false;
            ApplyLiveDraft(false, false, false);
            return true;
        }

        var remainingRoom = PlayerXpRules.ComputeAttributeRoom(draftBasePct);
        var nextTotal = state.BonusPoints + bonusPoints;
        var nextClamped = remainingRoom < 256 && remainingRoom < nextTotal ? remainingRoom : nextTotal;
        var added = Math.Max(0, nextClamped - state.BonusPoints);
        state.BonusPoints += added;
        state.RolledBonusPoints += added;
        return true;
    }

    /// <summary>Spends one bonus point on attribute <paramref name="attrIndex"/> if below 100.</summary>
    public void TrySpendPoint(int attrIndex)
    {
        if ((uint)attrIndex >= WorldPlayer.AttributeCount || state.BonusPoints <= 0 || draftBasePct[attrIndex] >= 100)
            return;

        draftBasePct[attrIndex]++;
        state.BonusPoints--;
        ApplyLiveDraft(true, attrIndex == 1, true);
    }

    /// <summary>Undoes one spent bonus point on attribute <paramref name="attrIndex"/> down to its snapshot value.</summary>
    public void TryUndoPoint(int attrIndex)
    {
        if ((uint)attrIndex >= WorldPlayer.AttributeCount
            || draftBasePct[attrIndex] <= snapshotBasePct[attrIndex]
            || state.BonusPoints >= state.RolledBonusPoints)
            return;

        draftBasePct[attrIndex]--;
        state.BonusPoints++;
        ApplyLiveDraft(true, attrIndex == 1, true);
    }

    /// <summary>Returns whether all bonus points have been spent (or all attributes are maxed), outputting a notice if not.</summary>
    public bool VerifyAllPointsSpent(out string? notice)
    {
        notice = null;

        if (!state.InLevelUpMode || state.BonusPoints <= 0)
            return true;

        if (session.Player.Attributes.AreAllBaseAttributesMaxed() || AreAllDraftMaxed())
        {
            state.BonusPoints = 0;
            return true;
        }

        var msg = content.IsLoaded ? content.Catalog.Tables.Domains.UiScreens.CharSheet.Messages.SpendRemainingText : string.Empty;

        if (msg.Length == 0 && content.IsLoaded)
            msg = content.Catalog.Tables.Domains.UiScreens.CharCreation.FlowTexts.SpendPointsNotice;

        notice = msg.Length > 0 ? msg : "You must spend all your bonus points first.";
        return false;
    }

    /// <summary>Commits allocated attributes, re-equips temporarily removed enchanted gear, and restores vitals.</summary>
    public (int? DeferredFatigue, int? DeferredSp) FinalizeAllocation(bool deferVitalsRestore)
    {
        if (!state.InLevelUpMode)
            return (null, null);

        var p = session.Player;
        var cls = content.Catalog.Characters.Classes[p.Identity.ClassIndex];

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
        {
            var v256 = ArenaRng.AttrPercentTo256(Math.Clamp(draftBasePct[i], 0, 100));
            p.Attributes.BaseAttrs256[i] = v256;
            p.Attributes.Attrs256[i] = v256;
        }

        progression.ReequipEnchantedWornItems(removedEnchantSlots, cls);
        p.RecomputeDerived(cls);
        p.ComputeEncumbranceByte();

        int? deferredFatigue = null;
        int? deferredSp = null;

        if (deferVitalsRestore)
        {
            p.Vitals.Fatigue = Math.Max(1, p.Vitals.Derived.Tiers.MaxFatigue);
            deferredFatigue = state.SavedFatigueBeforeLevelUp;

            if (state.SpRefilledByIntelEdit)
            {
                p.Vitals.Sp = p.Vitals.MaxSp;
                deferredSp = state.SavedSpBeforeLevelUp;
            }
            else p.Vitals.Sp = Math.Clamp(state.SavedSpBeforeLevelUp, 0, p.Vitals.MaxSp);
        }
        else
        {
            p.Vitals.Fatigue = Math.Clamp(state.SavedFatigueBeforeLevelUp, 0, Math.Max(1, p.Vitals.Derived.Tiers.MaxFatigue));
            p.Vitals.Sp = Math.Clamp(state.SavedSpBeforeLevelUp, 0, p.Vitals.MaxSp);
        }

        removedEnchantSlots.Clear();
        state.InLevelUpMode = false;
        state.BonusPoints = 0;
        state.RolledBonusPoints = 0;
        state.SpRefilledByIntelEdit = false;
        return (deferredFatigue, deferredSp);
    }

    private void ApplyLiveDraft(bool syncFatigueToMax, bool syncSpToMax, bool recomputeDerived)
    {
        var p = session.Player;
        var cls = content.Catalog.Characters.Classes[p.Identity.ClassIndex];

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
        {
            p.Attributes.BaseAttrs256[i] = ArenaRng.AttrPercentTo256(Math.Clamp(snapshotBasePct[i], 0, 100));
            p.Attributes.Attrs256[i] = ArenaRng.AttrPercentTo256(Math.Clamp(draftBasePct[i], 0, 100));
        }

        if (recomputeDerived)
        {
            p.RecomputeDerived(cls);
            p.ComputeEncumbranceByte();
        }

        if (syncSpToMax)
            state.SpRefilledByIntelEdit = true;

        if (syncFatigueToMax)
            p.Vitals.Fatigue = Math.Max(1, p.Vitals.Derived.Tiers.MaxFatigue);

        p.Vitals.Sp = state.SpRefilledByIntelEdit
            ? p.Vitals.MaxSp
            : Math.Clamp(state.SavedSpBeforeLevelUp, 0, p.Vitals.MaxSp);
    }

    private bool AreAllDraftMaxed()
    {
        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
        {
            if (draftBasePct[i] < 100)
                return false;
        }

        return true;
    }
}
