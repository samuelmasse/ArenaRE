namespace ArenaRE;

/// <summary>Polls stacked menu, list window, and spell-preview overlays, and dispatches submodal overlays.</summary>
[Level]
public class LevelShopModalController(
    AppMenuHost menuHost,
    LevelShopServiceRenderer renderer,
    LevelShopMenuListBuilder menuListBuilder,
    LevelShopRuntime runtime,
    LevelShopTransitions transitions,
    LevelShopTradeDispatcher trade,
    LevelShopCivicDispatcher civic,
    LevelShopSubmodalController submodals)
{
    /// <summary>Polls the active Mages Guild standard spell preview screen.</summary>
    public void UpdateSpellPreviewOverlay() => trade.UpdateSpellPreviewOverlay();

    /// <summary>Polls the active numeric entry prompt overlay.</summary>
    public void UpdateNumericInputOverlay() => submodals.UpdateNumericInputOverlay();

    /// <summary>Polls the active Yes/No (or 3-choice) confirmation modal.</summary>
    public void UpdateYesNoOverlay() => submodals.UpdateYesNoOverlay();

    /// <summary>Polls dismiss input for a centered shop marble message box.</summary>
    public void UpdateMessageBoxOverlay() => submodals.UpdateMessageBoxOverlay();

    /// <summary>Polls click or key dismiss input for a bottom <c>MENUSCRN.IMG</c> strip message.</summary>
    public void UpdateStripMessageOverlay() => submodals.UpdateStripMessageOverlay();

    /// <summary>Commits Yes (0), No (1), or optional third option (2) for Modern UI.</summary>
    public void ModernCommitYesNo(int choice) => submodals.ModernCommitYesNo(choice);

    /// <summary>Dismisses the active shop message box immediately for Modern UI.</summary>
    public void ModernDismissMessageBox() => submodals.ModernDismissMessageBox();

    /// <summary>Commits or cancels the active numeric input prompt for Modern UI.</summary>
    public void ModernResolveNumeric(bool commit) => submodals.ModernResolveNumeric(commit);

    /// <summary>Returns whether <paramref name="pos"/> lies on the active list's scroll arrows or scrollbar track.</summary>
    public bool IsPointOnListScrollControl(Vec2i pos)
    {
        ref readonly var layout = ref renderer.Hits.ListLayout;
        return AppMenuHost.ContainsInclusive(layout.UpRect, pos)
            || AppMenuHost.ContainsInclusive(layout.DownRect, pos)
            || AppMenuHost.ContainsInclusive(layout.ScrollbarRect, pos);
    }

    /// <summary>Executes menu option <paramref name="index"/> immediately for Modern UI.</summary>
    public void ModernSelectMenuOption(int index)
    {
        var (_, options) = menuListBuilder.BuildCurrentMenu();

        if ((uint)index >= (uint)options.Count)
            return;

        menuHost.Dissolve.Cancel();
        ExecuteMenuAction(ShopContextSeedRules.StripColorCodes(options[index]));
    }

    /// <summary>Steps back from a submenu or exits the shop to the level for Modern UI.</summary>
    public void ModernBackFromMenu()
    {
        menuHost.Dissolve.Cancel();

        if (runtime.Data.Nav.ActiveMenuPage != ShopMenuPage.Root)
            runtime.Data.Nav.ActiveMenuPage = ShopMenuPage.Root;
        else transitions.ExitShopToLevel();
    }

    /// <summary>Activates list row <paramref name="index"/> immediately for Modern UI.</summary>
    public void ModernSelectListItem(int index)
    {
        var (_, _, items) = menuListBuilder.BuildActiveListData();

        if ((uint)index >= (uint)items.Count)
            return;

        if (!trade.TryExecuteListSelection(runtime.Data.Nav.ActiveListPurpose, index))
            civic.ExecuteListSelection(runtime.Data.Nav.ActiveListPurpose, index);
    }

    /// <summary>Closes the active list overlay back to the shop menu for Modern UI.</summary>
    public void ModernCloseList()
    {
        ref var nav = ref runtime.Data.Nav;

        if (nav.ActiveListPurpose is ShopListPurpose.GuildBuySpells
            or ShopListPurpose.GuildBuyPotions
            or ShopListPurpose.GuildBuyMagicItems)
        {
            nav.ActiveMenuPage = ShopMenuPage.Root;
        }

        nav.ActiveOverlay = ShopOverlayKind.None;
    }

    /// <summary>Buys or backs out of the Mages Guild spell preview for Modern UI.</summary>
    public void ModernResolveSpellPreview(bool buy)
    {
        if (buy)
            trade.ModernSpellPreviewBuy();
        else trade.ModernSpellPreviewBack();
    }

    /// <summary>Polls the stacked building service menu overlay.</summary>
    public void UpdateMenuOverlay()
    {
        var controls = menuHost.Controls;
        var canClick = menuHost.CanAcceptRawClick;
        ref readonly var nav = ref runtime.Data.Nav;

        if (controls.MenuCancel.WasPressed || (canClick && menuHost.Mouse.IsSecondaryPressed()))
        {
            if (nav.ActiveMenuPage != ShopMenuPage.Root)
            {
                transitions.DissolveCurrentOverlayOut(() => runtime.Data.Nav.ActiveMenuPage = ShopMenuPage.Root);
                return;
            }

            CaptureStackedMenuExitCursor(renderer.Hits.MenuRects.Length);
            transitions.DissolveCurrentOverlayOut(transitions.ExitShopToLevel);
            return;
        }

        var (_, options) = menuListBuilder.BuildCurrentMenu();
        var chosen = ShopInputHelper.PollStackedMenuSelection(
            menuHost,
            renderer.Hits.MenuRects,
            nav.CursorPos,
            nav.StackedMenuOpenCursor,
            options.Count);

        if (chosen < 0 || chosen >= options.Count)
            return;

        var chosenLabel = ShopContextSeedRules.StripColorCodes(options[chosen]);
        CaptureStackedMenuExitCursor(options.Count);

        transitions.DissolveCurrentOverlayOut(() => ExecuteMenuAction(chosenLabel));
    }

    /// <summary>Polls the active scrollable stock, inventory, room, drink, or cure list overlay.</summary>
    public void UpdateListOverlay()
    {
        var controls = menuHost.Controls;
        ref var nav = ref runtime.Data.Nav;

        if (controls.MenuCancel.WasPressed || (menuHost.CanAcceptRawClick && menuHost.Mouse.IsSecondaryPressed()))
        {
            if (nav.ActiveListPurpose is ShopListPurpose.GuildBuySpells
                or ShopListPurpose.GuildBuyPotions
                or ShopListPurpose.GuildBuyMagicItems
                or ShopListPurpose.StoreBuyWeapons
                or ShopListPurpose.StoreBuyArmor)
            {
                nav.ActiveMenuPage = ShopMenuPage.Root;
            }

            nav.ActiveOverlay = ShopOverlayKind.None;
            return;
        }

        var (_, _, items) = menuListBuilder.BuildActiveListData();

        if (items.Count == 0
            && !menuHost.IsModernUiActive
            && nav.ActiveListPurpose == ShopListPurpose.GuildBuyMagicItems
            && ShopInputHelper.PollEmptyListBugConfirm(menuHost, in renderer.Hits.ListLayout, nav.CursorPos, ref nav.ListSelected))
        {
            trade.TryExecuteListSelection(nav.ActiveListPurpose, 0xFF);
            return;
        }

        var chosen = ShopInputHelper.PollListWindowSelection(
            menuHost,
            in renderer.Hits.ListLayout,
            nav.CursorPos,
            items.Count,
            ref nav.ListScroll,
            ref nav.ListSelected);

        if (chosen < 0 || chosen >= items.Count)
            return;

        if (!trade.TryExecuteListSelection(nav.ActiveListPurpose, chosen))
            civic.ExecuteListSelection(nav.ActiveListPurpose, chosen);
    }

    private void ExecuteMenuAction(string label)
    {
        if (label == "Exit")
        {
            transitions.ExitShopToLevel();
            return;
        }

        if (label == "Back")
        {
            runtime.Data.Nav.ActiveMenuPage = ShopMenuPage.Root;
            return;
        }

        if (label == "Main Quest Contact")
        {
            civic.RunMainQuestContact();
            return;
        }

        switch (runtime.Data.BuildingIdentity.ShopKind)
        {
            case ArenaShopKind.EquipmentStore:
                trade.ExecuteStoreMenuAction(label);
                break;

            case ArenaShopKind.MagesGuild:
                trade.ExecuteGuildMenuAction(label);
                break;

            case ArenaShopKind.Tavern:
                civic.ExecuteTavernMenuAction(label);
                break;

            case ArenaShopKind.Temple:
                civic.ExecuteTempleMenuAction(label);
                break;

            case ArenaShopKind.Palace:
                civic.ExecutePalaceMenuAction(label);
                break;
        }
    }

    private void CaptureStackedMenuExitCursor(int optionCount)
    {
        if (menuHost.IsModernUiActive)
            return;

        var rects = renderer.Hits.MenuRects;
        var count = Math.Min(rects.Length, optionCount);

        if (count <= 0)
            return;

        ref readonly var nav = ref runtime.Data.Nav;
        var bounded = ClassicUiBoxHelper.ClampOrWarpMenuCursor(
            nav.CursorPos,
            nav.StackedMenuOpenCursor,
            rects[0],
            rects[count - 1]);
        runtime.CaptureMenuExitCursor(bounded, nav.CursorPos);
    }
}
