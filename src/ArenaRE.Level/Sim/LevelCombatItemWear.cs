namespace ArenaRE;

/// <summary>Applies equipment durability wear, Silver damage doubling, and item or artifact breakage.</summary>
[Level]
public class LevelCombatItemWear(
    AppArenaContent content,
    WorldSession session,
    LevelPlayerMotor motor,
    LevelCombatState state)
{
    /// <summary>Applies Silver doubling, material wear, artifact half-wear, and breakage to slot <paramref name="slotIndex"/>.</summary>
    public (ushort AdjustedDamage, bool Broke) ApplyItemWear(
        int slotIndex, ushort damage, int targetCreatureTypeId, bool targetIsCreature, bool isBashing)
    {
        var inv = session.Player.Pack.Inventory;

        if ((uint)slotIndex >= (uint)inv.Length || !inv[slotIndex].IsOccupied)
            return (damage, false);

        ref var item = ref inv[slotIndex];
        var (savedDamage, wearAmount) = ComputeWearAmount(item, damage, targetCreatureTypeId, targetIsCreature, isBashing);

        if (item.IsArtifact)
            wearAmount = (ushort)(wearAmount >> 1);

        var newHealth = (ushort)(item.Durability.Condition - wearAmount);
        item.Durability.Condition = newHealth;
        var reachedZero = newHealth == 0;

        if (!reachedZero && (short)newHealth < 0 && newHealth > LevelCombatRules.BrokenUnderflowThreshold)
        {
            item.Durability.Condition = 0;
            reachedZero = true;
        }

        if (!reachedZero)
            return (savedDamage, false);

        HandlePlayerItemBroken(slotIndex);
        return (savedDamage, true);
    }

    /// <summary>Handles a player equipment item or artifact reaching zero durability.</summary>
    public void HandlePlayerItemBroken(int slotIndex)
    {
        var inv = session.Player.Pack.Inventory;

        if ((uint)slotIndex >= (uint)inv.Length || !inv[slotIndex].IsOccupied)
            return;

        var brokenItem = inv[slotIndex];

        if (brokenItem.IsArtifact)
        {
            var artIdx = brokenItem.RawType & 0x7F;
            var artName = ItemNamingRules.GetDisplayName(brokenItem, content.Catalog.Tables);
            RemovePlayerItemSlot(slotIndex);
            state.Telemetry.ActiveWeaponClass = LevelCombatInventoryRules.ComputeWeaponClass(inv);
            ShowArtifactBrokenNotice(artIdx, artName);
            return;
        }

        var copy = brokenItem;
        copy.IsUnidentified = true;
        var unidName = ItemNamingRules.GetDisplayName(copy, content.Catalog.Tables);
        inv[slotIndex].Durability.Condition = 0;
        inv[slotIndex].IsEquipped = false;
        motor.IsWeaponDrawn = false;
        state.Telemetry.ActiveWeaponClass = LevelCombatInventoryRules.ComputeWeaponClass(inv);
        var fmt = content.Catalog.Tables.Domains.LevelSim.CombatAndAi.CombatTriggers.BrokenItemFormat;
        motor.ShowMessage(LevelLootRules.FormatSingleStringPrintf(fmt, unidName), LevelCombatRules.BrokenBannerTicks);
    }

    private (ushort SavedDamage, ushort WearAmount) ComputeWearAmount(
        in InventoryItem item, ushort damage, int targetCreatureTypeId, bool targetIsCreature, bool isBashing)
    {
        var combatTables = content.Catalog.Tables.Combat;
        var golemCheck = LevelCombatMath.CheckGolemMaterial(targetCreatureTypeId, targetIsCreature, item);

        if (!golemCheck.CanHurt)
        {
            var golemLow = (byte)(golemCheck.Detail & 0xFF);

            if (golemCheck.Detail != -1 && golemLow != 0xFF && golemLow != 0)
                return (damage, (ushort)golemCheck.Detail);

            var highCheck = LevelCombatMath.CheckHighCreatureMaterial(
                targetCreatureTypeId, targetIsCreature, item, combatTables.MaterialNeededTable);

            if (highCheck.CanHurt && (highCheck.Detail & 0xFF) == 0)
                return (damage, (ushort)highCheck.Detail);
        }

        var adjusted = damage;

        if (targetIsCreature
            && LevelCombatMath.IsSlayableCreatureType(targetCreatureTypeId, combatTables.SlayableCreatureIds)
            && item.Enchant.Material == 2)
        {
            adjusted = (ushort)(adjusted << 1);
        }

        if (isBashing)
            return (adjusted, adjusted);

        var matIdx = item.IsEnchanted && item.Enchant.Material != InventoryItem.EnchantNone && item.Enchant.Material < 8
            ? item.Enchant.Material
            : 1;
        var scaledProduct = (ushort)(adjusted * combatTables.MaterialWearRates[matIdx]);
        var wear = (ushort)((ushort)(scaledProduct + 50u) / 100u);
        return (adjusted, wear);
    }

    private void RemovePlayerItemSlot(int slotIndex)
    {
        var inv = session.Player.Pack.Inventory;

        for (var i = slotIndex; i + 1 < inv.Length; i++)
            inv[i] = inv[i + 1];

        inv[^1] = default;
    }

    private void ShowArtifactBrokenNotice(int artifactIndex, string artifactName)
    {
        var ctx = new TextExpansionContext();
        ctx.Artifact.WornArtifactIndex = artifactIndex;
        var expanded = session.TextEngine.GetExpandedText(LevelCombatRules.BrokenSpecialTemplateId, ctx, session.Rng);
        motor.ShowMessage(!string.IsNullOrWhiteSpace(expanded) ? expanded.Trim() : $"Your {artifactName} has vanished!", 60);
    }
}
