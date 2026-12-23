namespace ArenaRE;

/// <summary>Shared stacked-menu and scrollable-list keyboard/mouse input readers for NPC dialogue screens.</summary>
internal static class NpcTalkInputHelper
{
    /// <summary>Reads keyboard navigation, hotkeys, digits, or clicks for a stacked NPC dialogue menu.</summary>
    public static int ReadStackedMenuSelection(
        AppMenuHost host,
        ref NpcTalkMenuState menu,
        Box2i[] menuRects,
        int optionCount,
        ReadOnlySpan<Keys> hotkeys)
    {
        if (optionCount <= 0)
            return -1;

        var chosen = -1;
        var controls = host.Controls;
        var stepY = controls.MenuNavigate.DigitalStep.Y;

        if (stepY < 0)
            menu.SelectedMenuIndex = (menu.SelectedMenuIndex + optionCount - 1) % optionCount;
        else if (stepY > 0)
            menu.SelectedMenuIndex = (menu.SelectedMenuIndex + 1) % optionCount;
        else if (controls.MenuConfirm.WasPressed || controls.MenuAdvance.WasPressed)
            chosen = menu.SelectedMenuIndex;
        else
        {
            for (var i = 0; i < hotkeys.Length && i < optionCount; i++)
            {
                if (host.Keyboard.IsKeyPressed(hotkeys[i]))
                {
                    chosen = i;
                    break;
                }
            }
        }

        for (var i = 0; i < optionCount && chosen < 0; i++)
        {
            if (host.Keyboard.IsKeyPressed(Keys.D1 + i))
                chosen = i;
        }

        if (chosen < 0 && host.Mouse.IsMainPressed())
        {
            if (!host.IsModernUiActive && menuRects.Length > 0)
            {
                var bounded = ClassicUiBoxHelper.ClampOrWarpMenuCursor(
                    menu.CursorPos,
                    menu.OpenedCursorPos,
                    menuRects[0],
                    menuRects[^1]);

                for (var i = 0; i < menuRects.Length; i++)
                {
                    if (bounded.Y >= menuRects[i].Min.Y)
                        chosen = i;
                }
            }
            else
            {
                for (var i = 0; i < menuRects.Length; i++)
                {
                    if (AppMenuHost.ContainsInclusive(menuRects[i], menu.CursorPos))
                        chosen = i;
                }
            }
        }

        return chosen;
    }

    /// <summary>Updates scroll/selection in a classic two-click list window and returns the confirmed item index or -1.</summary>
    public static int UpdateScrollableList(
        AppMenuHost host,
        ref NpcTalkMenuState menu,
        ArenaListWindowLayout layout,
        int itemCount)
    {
        var vis = Math.Max(1, layout.VisibleRows);
        var controls = host.Controls;
        var stepY = controls.MenuNavigate.DigitalStep.Y;

        if (stepY < 0 && menu.ListSelected > 0)
        {
            menu.ListSelected--;

            if (menu.ListSelected < menu.ListScroll)
                menu.ListScroll = menu.ListSelected;
        }
        else if (stepY > 0 && menu.ListSelected + 1 < itemCount)
        {
            menu.ListSelected++;

            if (menu.ListSelected >= menu.ListScroll + vis)
                menu.ListScroll = menu.ListSelected - vis + 1;
        }

        if (controls.MenuConfirm.WasPressed || controls.MenuAdvance.WasPressed)
            return Math.Clamp(menu.ListSelected, 0, itemCount - 1);

        if (host.CanAcceptRawClick && host.Mouse.IsMainPressed())
            return HandleScrollableListClick(ref menu, layout, itemCount, vis);

        return -1;
    }

    private static int HandleScrollableListClick(
        ref NpcTalkMenuState menu,
        ArenaListWindowLayout layout,
        int itemCount,
        int vis)
    {
        if (AppMenuHost.ContainsInclusive(layout.UpRect, menu.CursorPos) && menu.ListScroll > 0)
        {
            menu.ListScroll--;
            return -1;
        }

        if (AppMenuHost.ContainsInclusive(layout.DownRect, menu.CursorPos) && menu.ListScroll + vis < itemCount)
        {
            menu.ListScroll++;
            return -1;
        }

        var row = layout.HitTestRow(menu.CursorPos);

        if (row < 0 || menu.ListScroll + row >= itemCount)
            return -1;

        var clickedIdx = menu.ListScroll + row;

        if (clickedIdx == menu.ListSelected)
            return clickedIdx;

        menu.ListSelected = clickedIdx;
        return -1;
    }
}
