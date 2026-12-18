namespace ArenaRE;

/// <summary>Handles Temple healing, affliction curing, and donation blessings.</summary>
[Level]
public class LevelShopTempleController(
    AppAudio audio,
    WorldSession session,
    WorldShopServices shops,
    LevelShopRuntime runtime)
{
    /// <summary>Executes a chosen Temple stacked menu option.</summary>
    public void ExecuteMenuAction(string label)
    {
        switch (label)
        {
            case "Heal":
                BeginHeal();
                break;

            case "Cure Afflictions":
                OpenCuresList();
                break;

            case "Blessing":
                BeginBlessingPrompt();
                break;
        }
    }

    /// <summary>Applies immediate Temple healing and records the result message.</summary>
    public void ExecuteHeal()
    {
        if (shops.Temple.TryHealAtTemple(out var res))
        {
            audio.PlaySfx("FANFARE1.VOC", 0.85f, 0f);
            runtime.Data.Nav.StatusMessage = res.CostPaid == 0u
                ? $"On this holy day the temple restores {res.HpRestored} HP freely!"
                : $"Restored {res.HpRestored} HP for {res.CostPaid} gold.";
            return;
        }

        runtime.Data.Nav.StatusMessage = string.IsNullOrWhiteSpace(res.Reason)
            ? "The temple cannot heal you right now."
            : res.Reason;
    }

    /// <summary>Cleanses the selected affliction from the Temple cures list.</summary>
    public void SelectCure(int index)
    {
        var cures = runtime.Data.Stock.TempleCures;

        if ((uint)index >= (uint)cures.Count)
            return;

        var opt = cures[index];

        if (shops.Temple.TryApplyTempleCure(opt.Kind, out var res))
        {
            audio.PlaySfx("FANFARE1.VOC", 0.85f, 0f);
            runtime.Data.Nav.StatusMessage = res.CostPaid == 0u
                ? $"The temple freely cleanses your {opt.Name}!"
                : $"The priests cleanse your {opt.Name} for {res.CostPaid} gold.";
        }
        else
        {
            runtime.Data.Nav.StatusMessage = string.IsNullOrWhiteSpace(res.Reason)
                ? "The temple cannot cure that right now."
                : res.Reason;
        }

        runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.None;
    }

    /// <summary>Applies the player's entered donation amount toward a Temple blessing.</summary>
    public void CommitBlessingDonation(uint parsed)
    {
        var amount = (ushort)Math.Clamp(parsed, 0u, ushort.MaxValue);

        if (shops.Temple.TryBuyTempleBlessing(amount, out var bless))
        {
            audio.PlaySfx("FANFARE1.VOC", 0.85f, 0f);
            runtime.Data.Nav.StatusMessage = bless.BlessingGranted
                ? $"Your {bless.GoldDonated}g offering earns a divine blessing! (Combat bonus +{bless.NewBlessingBonus / 10}.)"
                : $"The temple gratefully accepts your {bless.GoldDonated}g donation.";
            return;
        }

        runtime.Data.Nav.StatusMessage = string.IsNullOrWhiteSpace(bless.Reason)
            ? "Your offering is insufficient for a blessing."
            : bless.Reason;
    }

    /// <summary>Commits the paid Temple heal confirmation choice.</summary>
    public void CommitHealChoice(int choice)
    {
        if (choice == 0)
            ExecuteHeal();
        else runtime.Data.Nav.StatusMessage = "You decline the temple's healing.";
    }

    private void BeginHeal()
    {
        if (session.Player.Vitals.Hp >= session.Player.Vitals.MaxHp)
        {
            runtime.Data.Nav.StatusMessage = "The priest examines you and smiles: 'You are already in full health.'";
            return;
        }

        var healCost = shops.Temple.ComputeHealCost();

        if (healCost == 0u)
        {
            ExecuteHeal();
            return;
        }

        runtime.BeginYesNo(
            ShopYesNoPurpose.ConfirmTempleHeal,
            (int)healCost,
            "TEMPLE HEALING",
            $"The priests will mend your wounds for {healCost} gold. Do you accept?",
            "Yes",
            "No",
            null);
    }

    private void OpenCuresList()
    {
        var cures = shops.Temple.GetAfflictionOptions();
        runtime.Data.Stock.TempleCures = cures;

        if (cures.Count == 0)
        {
            runtime.Data.Nav.StatusMessage = "You suffer from no disease, poison, curse, or drained attributes.";
            return;
        }

        runtime.OpenList(ShopListPurpose.TempleCures);
    }

    private void BeginBlessingPrompt()
    {
        var minCost = shops.Temple.ComputeBlessingCost();
        runtime.BeginNumericInput(
            ShopNumericPromptPurpose.TempleBlessingDonation,
            0,
            "TEMPLE DONATION",
            "How much gold will you donate to the temple?",
            $"Minimum donation: {minCost} gold",
            minCost.ToString(),
            6,
            false);
    }
}
