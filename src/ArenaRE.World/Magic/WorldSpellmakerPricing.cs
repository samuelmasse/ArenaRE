namespace ArenaRE;

/// <summary>Computes class-weighted Spellmaker costs, validates purchases, and inscribes custom spells.</summary>
[World]
public class WorldSpellmakerPricing(
    AppArenaContent content,
    WorldPlayer player,
    WorldSessionState sessionState,
    WorldSpellmakerForms forms)
{
    private SpellmakerCatalog SpellmakerTables => content.Catalog.Tables.Domains.WorldDomain.Spellmaker;

    /// <summary>Evaluates and stores the raw 16-bit effect cost for <paramref name="slotIndex"/> in <paramref name="draft"/>.</summary>
    public ushort? EvaluateSlotEffectCost(SpellmakerDraft draft, int slotIndex)
    {
        if ((uint)slotIndex >= SpellmakerCostRules.MaxEffectSlots || draft.GetEffectId(slotIndex) == SpellmakerDraft.EmptySlot)
            return 0;

        var form = forms.ResolveSlotFormDescriptor(draft, slotIndex);
        var cost = SpellmakerCostRules.EvaluateEffectCost(draft, slotIndex, form.Cost);

        if (cost.HasValue)
            draft.EffectCosts[slotIndex] = cost.Value;

        return cost;
    }

    /// <summary>Computes the displayed form cost for <paramref name="slotIndex"/> including class discount/surcharge.</summary>
    public ushort ComputeDisplayedSlotCost(SpellmakerDraft draft, int slotIndex)
    {
        if ((uint)slotIndex >= SpellmakerCostRules.MaxEffectSlots)
            return 0;

        var rawCost = draft.EffectCosts[slotIndex];
        var displayed = (ushort)(rawCost + rawCost);
        var factors = LookupClassCostFactors(player.Identity.ClassByte);

        if (factors != null)
        {
            var effectId = draft.GetEffectId(slotIndex);

            if (effectId < factors.Length)
                displayed = (ushort)(((uint)displayed * factors[effectId]) >> 1);
        }

        return displayed;
    }

    /// <summary>Computes total SP casting cost and gold inscription price for <paramref name="draft"/>.</summary>
    public SpellmakerCostSummary? ComputeCostSummary(SpellmakerDraft draft, bool fixSpellCostOverflow)
    {
        for (var s = 0; s < SpellmakerCostRules.MaxEffectSlots; s++)
        {
            if (draft.GetEffectId(s) == SpellmakerDraft.EmptySlot)
                continue;

            if (!EvaluateSlotEffectCost(draft, s).HasValue)
                return null;
        }

        forms.UpdateElementRequirement(draft);
        EnforceLowestTarget(draft);

        var targetMult = (ushort)(SpellmakerCostRules.ComputeTargetSteps(draft, (ushort)draft.TargetType) + 2u);
        var baseTotal = ComputeTotalEffectsCost(draft, player.Identity.ClassByte, fixSpellCostOverflow);
        var product = (uint)baseTotal * targetMult;
        var spellCost = fixSpellCostOverflow
            ? (ushort)Math.Min(product >> 1, 0xFFFFu)
            : (ushort)((ushort)product >> 1);
        var levelPlusOne = (ushort)Math.Max(1, player.Identity.Level + 1);
        var castingSp = (ushort)(spellCost / levelPlusOne);
        var goldPrice = fixSpellCostOverflow ? (uint)spellCost * 2u : (ushort)(spellCost + spellCost);

        return new(
            spellCost,
            castingSp,
            goldPrice,
            baseTotal,
            targetMult,
            [draft.EffectCosts[0], draft.EffectCosts[1], draft.EffectCosts[2]]);
    }

    /// <summary>Validates whether <paramref name="draft"/> can be purchased and inscribed.</summary>
    public bool CanPurchaseSpell(
        SpellmakerDraft draft,
        bool fixSpellCostOverflow,
        out string reason,
        out SpellmakerPurchaseStatus status)
    {
        var msgs = SpellmakerTables.Strings.Messages;

        if (string.IsNullOrWhiteSpace(draft.Name))
        {
            status = SpellmakerPurchaseStatus.NeedName;
            reason = msgs.NeedName;
            return false;
        }

        if (draft.ActiveEffectCount == 0)
        {
            status = SpellmakerPurchaseStatus.NeedEffect;
            reason = msgs.NeedEffect;
            return false;
        }

        var cost = ComputeCostSummary(draft, fixSpellCostOverflow);

        if (!cost.HasValue)
        {
            status = SpellmakerPurchaseStatus.CostFault;
            reason = string.Empty;
            return false;
        }

        if (player.Status.Gold < cost.Value.GoldCreationPrice)
        {
            status = SpellmakerPurchaseStatus.NotEnoughGold;
            reason = msgs.NoGold;
            return false;
        }

        if (FindFreeCustomSpellSlot() < 0)
        {
            status = SpellmakerPurchaseStatus.NoRoom;
            reason = msgs.NoRoom;
            return false;
        }

        status = SpellmakerPurchaseStatus.Purchased;
        reason = string.Empty;
        return true;
    }

    /// <summary>Purchases and inscribes <paramref name="draft"/> into the player's custom spellbook.</summary>
    public SpellmakerPurchaseResult CommitCraftedSpell(SpellmakerDraft draft, bool fixSpellCostOverflow)
    {
        if (!CanPurchaseSpell(draft, fixSpellCostOverflow, out var reason, out var status))
        {
            if (status == SpellmakerPurchaseStatus.NoRoom)
                draft.Clear();

            return new(status, false, reason, null, -1, -1, 0u);
        }

        var cost = ComputeCostSummary(draft, fixSpellCostOverflow)!.Value;
        draft.Cost = cost.BaseSpellCost;
        var freeSlot = FindFreeCustomSpellSlot();
        var spellDef = draft.ToSpellDefinition(freeSlot);

        while (sessionState.Archive.CustomSpells.Count <= freeSlot)
            sessionState.Archive.CustomSpells.Add(default);

        sessionState.Archive.CustomSpells[freeSlot] = spellDef;
        var knownId = freeSlot | 0x80;
        player.Pack.KnownSpellIds.Add(knownId);
        player.Status.Gold -= cost.GoldCreationPrice;

        var msg = SpellmakerTables.Strings.Messages.Inscribed;
        draft.Clear();
        return new(SpellmakerPurchaseStatus.Purchased, true, msg, spellDef, freeSlot, knownId, cost.GoldCreationPrice);
    }

    private static void EnforceLowestTarget(SpellmakerDraft draft)
    {
        var (lowest, isFixed) = SpellmakerCostRules.ComputeLowestTarget(draft);

        if (!isFixed && (byte)lowest > (byte)draft.TargetType)
            draft.TargetType = (SpellmakerTargetType)(byte)lowest;
    }

    private byte[]? LookupClassCostFactors(byte classByte)
    {
        if (!content.IsLoaded)
            return null;

        var magic = content.Catalog.Tables.Magic;
        return classByte switch
        {
            SpellmakerCostRules.ClassByteHealer => magic.HealerSpellCostFactors,
            SpellmakerCostRules.ClassByteMage => magic.MageSpellCostFactors,
            SpellmakerCostRules.ClassByteNightblade => magic.NightbladeSpellCostFactors,
            _ => null,
        };
    }

    private ushort ComputeTotalEffectsCost(SpellmakerDraft draft, byte classByte, bool fixOverflow)
    {
        var factors = LookupClassCostFactors(classByte);

        if (factors == null)
        {
            var sum32 = (uint)draft.EffectCosts[0] + draft.EffectCosts[1] + draft.EffectCosts[2];
            return fixOverflow ? (ushort)Math.Min(sum32, 0xFFFFu) : (ushort)sum32;
        }

        ushort wrappedSum = 0;
        uint wideSum = 0;

        for (var slot = 0; slot < SpellmakerCostRules.MaxEffectSlots; slot++)
        {
            var effectId = draft.GetEffectId(slot);

            if (effectId == SpellmakerDraft.EmptySlot || effectId >= factors.Length)
                continue;

            var halfProd = ((uint)draft.EffectCosts[slot] * factors[effectId]) >> 1;
            wrappedSum = (ushort)(wrappedSum + (ushort)halfProd);
            wideSum += halfProd;
        }

        return fixOverflow ? (ushort)Math.Min(wideSum, 0xFFFFu) : wrappedSum;
    }

    private int FindFreeCustomSpellSlot()
    {
        for (var s = 0; s < SpellmakerCostRules.MaxCustomSpellSlots; s++)
        {
            if (s >= sessionState.Archive.CustomSpells.Count || !sessionState.Archive.CustomSpells[s].IsDefined)
                return s;
        }

        return -1;
    }
}
