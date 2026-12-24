namespace ArenaRE;

/// <summary>Handles Temple healing, affliction curing, and donation blessings.</summary>
[Level]
public class LevelShopTempleController(
    AppArenaContent content,
    WorldSession session,
    WorldShopServices shops,
    LevelShopRuntime runtime)
{
    private ShopUiTempleMessages TempleUi => content.Catalog.Tables.Domains.UiScreens.ShopUi.Temple;
    private string NoGoldMessage => content.Catalog.Tables.Domains.WorldDomain.Shops.NoGoldMessage;

    /// <summary>Executes a chosen Temple stacked menu option.</summary>
    public void ExecuteMenuAction(string label)
    {
        switch (label)
        {
            case "Bless":
            case "Blessing":
                BeginBlessingPrompt();
                break;

            case "Cure":
            case "Cure Afflictions":
                OpenCuresList();
                break;

            case "Heal":
                BeginHeal();
                break;
        }
    }

    /// <summary>Applies immediate Temple healing and displays the classic temple strip message.</summary>
    public void ExecuteHeal()
    {
        var playerName = session.Player.Identity.Name;

        if (session.Player.Vitals.Hp >= session.Player.Vitals.MaxHp)
        {
            runtime.ShowStripMessage(FormatSingleArg(TempleUi.FullHealthFormat, playerName));
            return;
        }

        if (shops.Temple.TryHealAtTemple(true, out _))
        {
            runtime.Flags.HudDirtyOnExit = true;
            runtime.ShowStripMessage(
                FormatSingleArg(TempleUi.HealedFormat, playerName),
                () => session.Player.Vitals.Hp = session.Player.Vitals.MaxHp);
            return;
        }

        runtime.ShowStripMessage(NoGoldMessage);
    }

    /// <summary>Cleanses the selected affliction from the Temple cures list.</summary>
    public void SelectCure(int index)
    {
        var cures = runtime.Data.Stock.TempleCures;

        if ((uint)index >= (uint)cures.Count)
            return;

        var opt = cures[index];

        if (shops.Temple.TryApplyTempleCure(opt.Kind, out _))
        {
            runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.None;
            return;
        }

        runtime.ShowStripMessage(NoGoldMessage);
    }

    /// <summary>Applies the player's entered donation amount toward a Temple blessing.</summary>
    public void CommitBlessingDonation(uint parsed)
    {
        var amount = (ushort)Math.Clamp(parsed, 0u, ushort.MaxValue);

        if (amount == 0)
            return;

        var minCost = (ushort)(shops.Temple.ComputeBlessingCost() & 0xFFFFu);

        if (amount >= minCost)
        {
            if (session.Player.Status.Gold < amount)
            {
                runtime.ShowStripMessage(NoGoldMessage);
                return;
            }

            shops.Temple.TryBuyTempleBlessing(amount, out _);
        }

        runtime.ShowStripMessage(TempleUi.BlessingReceived);
    }

    /// <summary>Commits the paid Temple heal confirmation choice.</summary>
    public void CommitHealChoice(int choice)
    {
        if (choice == 0)
            ExecuteHeal();
    }

    private void BeginHeal()
    {
        if (session.Player.Vitals.Hp >= session.Player.Vitals.MaxHp)
        {
            runtime.ShowStripMessage(FormatSingleArg(TempleUi.FullHealthFormat, session.Player.Identity.Name));
            return;
        }

        var healCost = shops.Temple.ComputeHealCost();

        if (healCost == 0u)
        {
            ExecuteHeal();
            return;
        }

        runtime.Flags.LingeringHaggleButtonsImg = "YESNO.IMG";
        var prompt = FormatSingleArg(TempleUi.HealCostFormat, healCost.ToString());
        runtime.BeginYesNo(
            ShopYesNoPurpose.ConfirmTempleHeal,
            (int)healCost,
            string.Empty,
            prompt,
            "Yes",
            "No",
            "Cancel");
    }

    private void OpenCuresList()
    {
        var cures = shops.Temple.GetAfflictionOptions();
        runtime.Data.Stock.TempleCures = cures;

        if (cures.Count == 0)
        {
            runtime.ShowStripMessage(FormatSingleArg(TempleUi.CureNoneFormat, session.Player.Identity.Name));
            return;
        }

        runtime.OpenList(ShopListPurpose.TempleCures);
    }

    private void BeginBlessingPrompt() =>
        runtime.BeginNumericInput(
            ShopNumericPromptPurpose.TempleBlessingDonation,
            0,
            string.Empty,
            TempleUi.DonationPrompt,
            null,
            string.Empty,
            4,
            true);

    private static string FormatSingleArg(string format, string arg) =>
        format
            .Replace("%s", arg, StringComparison.Ordinal)
            .Replace("%u", arg, StringComparison.Ordinal)
            .Replace("%d", arg, StringComparison.Ordinal)
            .Replace("%ld", arg, StringComparison.Ordinal);
}
