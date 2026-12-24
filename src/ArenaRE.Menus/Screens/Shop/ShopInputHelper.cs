namespace ArenaRE;

/// <summary>Shared keyboard and mouse polling helpers for shop menus, list windows, digits, and Spellmaker text.</summary>
public static class ShopInputHelper
{
    /// <summary>Polls digit hotkeys and mouse hits against a stacked menu and returns the chosen index or -1.</summary>
    public static int PollStackedMenuSelection(
        AppMenuHost menuHost,
        Box2i[] menuRects,
        Vec2i cursorPos,
        Vec2i openedCursorPos,
        int optionCount)
    {
        var keyboard = menuHost.Keyboard;
        var chosen = -1;

        for (var i = 0; i < Math.Min(9, optionCount); i++)
        {
            if (keyboard.IsKeyPressed(Keys.D1 + i))
                chosen = i;
        }

        if (menuHost.CanAcceptRawClick && menuHost.Mouse.IsMainPressed())
        {
            var count = Math.Min(menuRects.Length, optionCount);

            if (!menuHost.IsModernUiActive && count > 0)
            {
                var bounded = ClassicUiBoxHelper.ClampOrWarpMenuCursor(
                    cursorPos,
                    openedCursorPos,
                    menuRects[0],
                    menuRects[count - 1]);

                for (var i = 0; i < count; i++)
                {
                    if (bounded.Y >= menuRects[i].Min.Y)
                        chosen = i;
                }
            }
            else
            {
                for (var i = 0; i < count; i++)
                {
                    if (AppMenuHost.ContainsInclusive(menuRects[i], cursorPos))
                        chosen = i;
                }
            }
        }

        return chosen;
    }

    /// <summary>Polls classic empty-list Enter or two-click confirmation for the classic guild stock quirk.</summary>
    public static bool PollEmptyListBugConfirm(
        AppMenuHost menuHost, in ArenaListWindowLayout layout, Vec2i cursorPos, ref int selected)
    {
        if (menuHost.Controls.MenuConfirm.WasPressed)
            return true;

        if (!menuHost.CanAcceptRawClick
            || !menuHost.Mouse.IsMainPressed()
            || !AppMenuHost.ContainsInclusive(layout.LinesRect, cursorPos))
            return false;

        var clicked = ComputeEmptyListWrappedIndex(layout.LinesRect.Min.Y, Math.Max(1, layout.RowHeight), cursorPos.Y);

        if (clicked == selected)
            return true;

        selected = clicked;
        return false;
    }

    private static int ComputeEmptyListWrappedIndex(int minY, int rowHeight, int mouseY)
    {
        var ax = (ushort)minY;
        ushort dx = 0;

        for (var i = 0; i < 65535; i++)
        {
            ax = (ushort)(ax + rowHeight);

            if (mouseY > ax)
                dx++;
        }

        return dx;
    }

    /// <summary>Polls classic popup list scrolling and two-click / Enter selection, returning the confirmed row or -1.</summary>
    public static int PollListWindowSelection(
        AppMenuHost menuHost,
        in ArenaListWindowLayout layout,
        Vec2i cursorPos,
        int count,
        ref int scroll,
        ref int selected)
    {
        if (count <= 0)
            return -1;

        var controls = menuHost.Controls;
        var visible = Math.Max(1, layout.VisibleRows);
        ApplyListKeyboardNavigation(controls, count, visible, ref scroll, ref selected);

        if (controls.MenuConfirm.WasPressed)
            return selected;

        if (!menuHost.CanAcceptRawClick || !menuHost.Mouse.IsMainPressed())
            return -1;

        return HandleListMouseClick(in layout, cursorPos, count, visible, ref scroll, ref selected);
    }

    /// <summary>Polls numeric ASCII digits and Backspace into <paramref name="inputBuffer"/>.</summary>
    public static void PollNumericDigits(RootKeyboard keyboard, StringBuilder inputBuffer, int maxDigits)
    {
        if (keyboard.IsKeyPressedRepeated(Keys.Backspace) && inputBuffer.Length > 0)
            inputBuffer.Length--;

        if (keyboard.Text.Count > 0)
        {
            for (var i = 0; i < keyboard.Text.Count; i++)
            {
                var rune = keyboard.Text[i];

                if (rune.Value is >= '0' and <= '9' && inputBuffer.Length < maxDigits)
                    inputBuffer.Append((char)rune.Value);
            }

            return;
        }

        for (var d = 0; d < 10; d++)
        {
            if ((keyboard.IsKeyPressed(Keys.D0 + d) || keyboard.IsKeyPressed(Keys.Keypad0 + d))
                && inputBuffer.Length < maxDigits)
            {
                inputBuffer.Append((char)('0' + d));
            }
        }
    }

    /// <summary>Polls printable ASCII spell name characters into <paramref name="inputBuffer"/> and updates the draft.</summary>
    public static bool PollSpellNameTextEntry(RootKeyboard keyboard, StringBuilder inputBuffer, WorldSpellmaker spellmaker)
    {
        var hadKey = false;

        if (keyboard.IsKeyPressedRepeated(Keys.Backspace))
        {
            hadKey = true;

            if (inputBuffer.Length > 0)
            {
                inputBuffer.Length--;
                spellmaker.SetSpellName(inputBuffer.ToString());
            }
        }

        if (keyboard.Text.Count > 0)
        {
            for (var i = 0; i < keyboard.Text.Count; i++)
            {
                var rune = keyboard.Text[i];

                if (rune.Value is >= 32 and <= 126)
                {
                    hadKey = true;

                    if (inputBuffer.Length < SpellmakerDraft.MaxSpellNameLength)
                        inputBuffer.Append((char)rune.Value);
                }
            }

            spellmaker.SetSpellName(inputBuffer.ToString());
            return hadKey;
        }

        hadKey |= AppendFallbackAsciiKeyPresses(keyboard, inputBuffer);
        spellmaker.SetSpellName(inputBuffer.ToString());
        return hadKey;
    }

    private static void ApplyListKeyboardNavigation(
        AppControls controls,
        int count,
        int visible,
        ref int scroll,
        ref int selected)
    {
        var navStep = controls.MenuNavigate.DigitalStep.Y;
        var pageStep = controls.MenuPage.DigitalStep;

        if (navStep < 0 && selected > 0)
            selected--;
        else if (navStep > 0 && selected < count - 1)
            selected++;
        else if (pageStep < 0)
            selected = Math.Max(0, selected - visible);
        else if (pageStep > 0)
            selected = Math.Min(count - 1, selected + visible);

        if (selected < scroll)
            scroll = selected;
        else if (selected >= scroll + visible)
            scroll = selected - visible + 1;
    }

    private static int HandleListMouseClick(
        in ArenaListWindowLayout layout,
        Vec2i cursorPos,
        int count,
        int visible,
        ref int scroll,
        ref int selected)
    {
        if (TryHandleListScrollArrows(in layout, cursorPos, count, visible, ref scroll, ref selected))
            return -1;

        if (!AppMenuHost.ContainsInclusive(layout.LinesRect, cursorPos))
            return -1;

        var stepCount = count - 1;

        if (stepCount <= 0)
            return scroll < count ? scroll : count - 1;

        var rowY = layout.LinesRect.Min.Y;
        var rowHeight = Math.Max(1, layout.RowHeight);
        var clickedIdx = scroll;

        for (var step = 0; step < stepCount; step++)
        {
            rowY += rowHeight;

            if (cursorPos.Y > rowY)
                clickedIdx++;
        }

        if (clickedIdx >= count)
            clickedIdx = count - 1;

        if (clickedIdx == selected)
            return clickedIdx;

        selected = clickedIdx;
        return -1;
    }

    private static bool TryHandleListScrollArrows(
        in ArenaListWindowLayout layout,
        Vec2i cursorPos,
        int count,
        int visible,
        ref int scroll,
        ref int selected)
    {
        if (AppMenuHost.ContainsInclusive(layout.UpRect, cursorPos))
        {
            if (selected > 0)
            {
                selected--;

                if (selected < scroll)
                    scroll = selected;
            }

            return true;
        }

        if (AppMenuHost.ContainsInclusive(layout.DownRect, cursorPos))
        {
            if (selected < count - 1)
            {
                selected++;

                if (selected >= scroll + visible && scroll + visible < count)
                    scroll++;
            }

            return true;
        }

        return false;
    }

    private static bool AppendFallbackAsciiKeyPresses(RootKeyboard keyboard, StringBuilder inputBuffer)
    {
        var hadKey = false;

        for (var c = 0; c < 26; c++)
        {
            if (keyboard.IsKeyPressed(Keys.A + c))
            {
                hadKey = true;

                if (inputBuffer.Length < SpellmakerDraft.MaxSpellNameLength)
                {
                    var shift = keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift);
                    inputBuffer.Append((char)((shift ? 'A' : 'a') + c));
                }
            }
        }

        for (var d = 0; d < 10; d++)
        {
            if (keyboard.IsKeyPressed(Keys.D0 + d) || keyboard.IsKeyPressed(Keys.Keypad0 + d))
            {
                hadKey = true;

                if (inputBuffer.Length < SpellmakerDraft.MaxSpellNameLength)
                    inputBuffer.Append((char)('0' + d));
            }
        }

        if (keyboard.IsKeyPressed(Keys.Space))
        {
            hadKey = true;

            if (inputBuffer.Length < SpellmakerDraft.MaxSpellNameLength)
                inputBuffer.Append(' ');
        }

        return hadKey;
    }
}
