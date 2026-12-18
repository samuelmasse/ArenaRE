namespace ArenaRE;

/// <summary>Activates player potions, charged enchanted gear, artifacts, item removal, and inspection descriptions.</summary>
[Level]
public class LevelMagicItemUsage(
    AppArenaContent content,
    WorldSession session,
    LevelPlayerMotor motor,
    LevelSoundQueue sounds,
    LevelMagicState state,
    LevelMagicEffectSlots effects,
    LevelMagicWorldSpells worldSpells,
    LevelMagicCaster caster)
{
    /// <summary>Returns whether player inventory slot <paramref name="slotIndex"/> has an active usable effect.</summary>
    public bool ItemHasEffect(int slotIndex)
    {
        var inv = session.Player.Pack.Inventory;
        return (uint)slotIndex < (uint)inv.Length && LevelMagicItemRules.ItemHasEffect(inv[slotIndex]);
    }

    /// <summary>Activates a potion, charged enchanted item, spell accessory, or artifact in slot <paramref name="slotIndex"/>.</summary>
    public MagicUseItemOutcome TryUseInventoryItem(int slotIndex)
    {
        var inv = session.Player.Pack.Inventory;

        if ((uint)slotIndex >= (uint)inv.Length || !LevelMagicItemRules.ItemHasEffect(inv[slotIndex]))
            return MagicUseItemOutcome.NoEffect;

        worldSpells.ClearWaitingWorldSpells();
        var item = inv[slotIndex];

        if (item.RawType == LevelMagicConstants.ArtifactOghmaInfinium)
        {
            UseOghmaInfinium(slotIndex);
            return MagicUseItemOutcome.OghmaUsed;
        }

        if (item.RawType == LevelMagicConstants.ArtifactGoldCharm)
            return LevelMagicItemRules.MapGoldCharmOutcome(UseGoldCharm(slotIndex));

        if (item.RawType == LevelMagicConstants.ArtifactOpenCharm)
            return UseOpenCharm(slotIndex) == MagicCharmOutcome.Activated
                ? MagicUseItemOutcome.Used
                : MagicUseItemOutcome.AlreadyUsedToday;

        if (item.DosCategory == InventoryItem.DosCategoryStack)
        {
            DrinkPotionSlot(slotIndex);
            return MagicUseItemOutcome.Drunk;
        }

        ushort divisor = 15;

        if (item.DosCategory == InventoryItem.DosCategoryAccessory)
        {
            if (!item.IsArtifact)
            {
                divisor = LevelMagicItemRules.GetAccessoryCastLevel(content.Catalog.Tables.Items, item.RawType);

                if (item.AccessoryKind == InventoryItem.AccessoryKindSpell)
                    return UseSpellAccessory(slotIndex, item, divisor);
            }
        }
        else if (item.DosCategory != InventoryItem.DosCategoryArmor && item.DosCategory != InventoryItem.DosCategoryWeapon)
            return MagicUseItemOutcome.InvalidCategory;

        return CastChargedItem(slotIndex, divisor);
    }

    /// <summary>Decrements a potion stack or removes and compacts the inventory slot at <paramref name="slotIndex"/>.</summary>
    public void RemovePlayerItem(int slotIndex)
    {
        var inv = session.Player.Pack.Inventory;

        if ((uint)slotIndex >= (uint)inv.Length)
            return;

        UnequipEnchantment(slotIndex);

        if (inv[slotIndex].DosCategory == InventoryItem.DosCategoryStack)
        {
            inv[slotIndex].IsOccupied = true;
            var remaining = (ushort)(inv[slotIndex].Metrics.WeightOrStack - 1);
            inv[slotIndex].Metrics.WeightOrStack = remaining;

            if ((short)remaining >= 0)
                return;
        }

        for (var i = slotIndex; i < inv.Length - 1; i++)
            inv[i] = inv[i + 1];

        inv[^1] = default;
    }

    /// <summary>Updates whether an item can be dropped at the player's current square.</summary>
    public bool CheckDropPlace() => worldSpells.CheckDropPlace();

    /// <summary>Builds the CR-delimited inspection description for inventory slot <paramref name="slotIndex"/>.</summary>
    public string BuildItemDescription(int slotIndex)
    {
        var inv = session.Player.Pack.Inventory;
        return (uint)slotIndex < (uint)inv.Length
            ? LevelMagicItemRules.BuildItemDescription(inv[slotIndex], content.Catalog.Tables)
            : string.Empty;
    }

    private MagicUseItemOutcome UseSpellAccessory(int slotIndex, in InventoryItem item, ushort divisor)
    {
        var inv = session.Player.Pack.Inventory;

        if (item.Metrics.HandsOrCharges == 0)
        {
            BreakUsedItem(slotIndex);
            return MagicUseItemOutcome.Broke;
        }

        inv[slotIndex].Metrics.HandsOrCharges--;
        caster.CastItemSpell(item.Enchant.Payload, (byte)(divisor & 0xFF), true);
        return MagicUseItemOutcome.Used;
    }

    private MagicUseItemOutcome CastChargedItem(int slotIndex, ushort divisor)
    {
        var inv = session.Player.Pack.Inventory;
        var item = inv[slotIndex];
        var spellId = LevelMagicItemRules.ResolveItemSpellId(item, content.Catalog.Tables.Items);
        var spellOpt = session.State.Archive.TryGetSpell(spellId);
        var spellCost = spellOpt != null ? spellOpt.Value.Cost : (ushort)0;
        var oldHealth = item.Durability.Condition;

        if (item.IsArtifact)
        {
            var newHealth = (ushort)(oldHealth - (ushort)(spellCost >> 1));
            inv[slotIndex].Durability.Condition = newHealth;
            state.Cast.LastCastCost = 0x8000;
            caster.CastItemSpell(spellId, 20, true);

            if ((short)newHealth >= 0)
                return MagicUseItemOutcome.Used;

            BreakUsedItem(slotIndex);
            return MagicUseItemOutcome.Broke;
        }

        if (divisor == 0)
            return MagicUseItemOutcome.DivideByZero;

        var wear = (ushort)(spellCost / divisor);
        inv[slotIndex].Durability.Condition = (ushort)(oldHealth - wear);

        if (oldHealth < wear)
        {
            BreakUsedItem(slotIndex);
            return MagicUseItemOutcome.Broke;
        }

        caster.CastItemSpell(spellId, (byte)(divisor & 0xFF), true);
        return MagicUseItemOutcome.Used;
    }

    private void BreakUsedItem(int slotIndex)
    {
        var inv = session.Player.Pack.Inventory;

        if ((uint)slotIndex >= (uint)inv.Length || !inv[slotIndex].IsOccupied)
            return;

        var name = ItemNamingRules.GetDisplayName(inv[slotIndex], content.Catalog.Tables);
        var isArtifact = inv[slotIndex].IsArtifact;
        var isWeapon = inv[slotIndex].DosCategory == InventoryItem.DosCategoryWeapon;
        inv[slotIndex].Durability.Condition = 0;

        if (isArtifact)
        {
            if (isWeapon && inv[slotIndex].IsEquipped)
                motor.IsWeaponDrawn = false;

            RemovePlayerItem(slotIndex);
            session.Player.Pack.SortInventory();
            sounds.Enqueue("CLANK.VOC", 0.90f);
            motor.ShowMessage($"{name} has vanished into the ether!", 60);
            return;
        }

        inv[slotIndex].IsUnidentified = true;

        if (inv[slotIndex].IsEquipped)
        {
            UnequipEnchantment(slotIndex);
            inv[slotIndex].IsEquipped = false;

            if (isWeapon)
                motor.IsWeaponDrawn = false;
        }

        sounds.Enqueue("CLANK.VOC", 0.90f);
        motor.ShowMessage($"Your {name} is broken!", 60);
    }

    private void DrinkPotionSlot(int slotIndex)
    {
        var inv = session.Player.Pack.Inventory;
        var item = inv[slotIndex];
        var spellId = item.Enchant.Payload != 0 || item.SubType == 0
            ? item.Enchant.Payload
            : LevelMagicItemRules.ResolvePotionSpellId(content.Catalog.Tables.Magic, item.SubType);

        if (spellId == 0xFF)
        {
            session.Player.Vitals.Sp = Math.Min(session.Player.Vitals.MaxSp, session.Player.Vitals.Sp + 25);
            sounds.Enqueue("BURST5.VOC", 0.78f);
            motor.ShowMessage("You restore 25 spell points.", 45);
        }
        else
        {
            caster.CastItemSpell(spellId, 16, true);
            sounds.Enqueue("BURST5.VOC", 0.78f);
            motor.ShowMessage($"You drink {ArenaCatalogs.GetPotion(item.SubType).Name}.", 45);
        }

        RemovePlayerItem(slotIndex);
        session.Player.Pack.SortInventory();
    }

    private MagicCharmOutcome UseGoldCharm(int slotIndex)
    {
        var inv = session.Player.Pack.Inventory;
        var day = CharmDayOfYear();

        if (day == inv[slotIndex].Metrics.WeightOrStack)
        {
            ShowCharmAlreadyUsed();
            return MagicCharmOutcome.AlreadyUsed;
        }

        inv[slotIndex].Metrics.WeightOrStack = day;
        var goldFound = session.Rng.Range(10, 101);
        var newHealth = (ushort)(inv[slotIndex].Durability.Condition - goldFound);
        inv[slotIndex].Durability.Condition = newHealth;

        if ((short)newHealth < 0)
        {
            inv[slotIndex].Durability.Condition = 0;
            BreakUsedItem(slotIndex);
            return MagicCharmOutcome.Broken;
        }

        session.Player.Status.Gold += goldFound;
        var fmt = content.Catalog.Tables.Domains.LevelSim.RestAndVision.MagicMessages.GoldCharmFormat;
        var msg = fmt.Replace("%d", goldFound.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        sounds.Enqueue("BURST5.VOC", 0.85f);
        motor.ShowMessage(msg, 50);
        return MagicCharmOutcome.Activated;
    }

    private MagicCharmOutcome UseOpenCharm(int slotIndex)
    {
        var inv = session.Player.Pack.Inventory;
        var day = CharmDayOfYear();

        if (day == inv[slotIndex].Metrics.WeightOrStack)
        {
            ShowCharmAlreadyUsed();
            return MagicCharmOutcome.AlreadyUsed;
        }

        inv[slotIndex].Metrics.WeightOrStack = day;
        worldSpells.SetOpenSpellPower(LevelMagicConstants.OpenSpellAlwaysPower);
        sounds.Enqueue("BURST5.VOC", 0.85f);
        var (tx, ty) = worldSpells.GetTileAhead(116);

        if (!worldSpells.TryApplyOpenSpellAt(tx, ty))
            motor.ShowMessage("The Skeleton's Key is ready to unlock a door.", 45);

        return MagicCharmOutcome.Activated;
    }

    private void UseOghmaInfinium(int slotIndex)
    {
        if (!state.Events.TryRaiseOghmaInfiniumUsed(LevelMagicConstants.OghmaBonusPoints))
            LevelMagicItemRules.DistributeOghmaBonus(session.Player, content.Catalog.Characters.Classes);

        RemovePlayerItem(slotIndex);
        session.Player.Pack.SortInventory();
        sounds.Enqueue("FANFARE2.VOC", 0.95f);
        motor.ShowMessage("The Oghma Infinium grants +50 attribute points and vanishes!", 90);
    }

    private void UnequipEnchantment(int slotIndex)
    {
        var item = session.Player.Pack.Inventory[slotIndex];

        if (!item.IsOccupied)
            return;

        if (item.IsEquipped)
        {
            if (item.IsEnchanted && item.Enchant.Suffix != InventoryItem.EnchantNone
                && item.Enchant.TargetAttr < WorldPlayer.AttributeCount)
            {
                var player = session.Player;
                var pctVal = ArenaRng.Scale256ToPercentSigned(player.Attributes.Attrs256[item.Enchant.TargetAttr]);
                var bonusPct = item.Enchant.Payload;
                var reducedByte = (byte)((byte)(pctVal & 0xFF) - bonusPct);
                var scaledBack = ArenaRng.ScalePercentTo256Signed((pctVal & ~0xFF) | reducedByte);
                player.Attributes.Attrs256[item.Enchant.TargetAttr] = (byte)Math.Clamp(scaledBack, 0, 255);
                effects.RebaseDrainSnapshots(Math.Clamp(ArenaRng.ScalePercentTo256Signed(bonusPct), 0, 255), item.Enchant.TargetAttr);
            }

            if (item.Enchant.Payload == LevelMagicConstants.EnchantValueSpecialC1)
                session.State.Flags.PendingFlags = (ushort)(session.State.Flags.PendingFlags & ~LevelMagicConstants.PendingFlagSlowJump);
        }

        session.Player.RecomputeDerivedStats();
    }

    private ushort CharmDayOfYear() =>
        (ushort)((session.Clock.TotalMinutes % WorldClock.MinutesPerYear) / WorldClock.MinutesPerDay);

    private void ShowCharmAlreadyUsed() =>
        motor.ShowMessage(content.Catalog.Tables.Domains.LevelSim.RestAndVision.MagicMessages.CharmUsed, 45);
}
