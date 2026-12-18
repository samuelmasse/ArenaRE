namespace ArenaRE;

/// <summary>Handles input for stat allocation, inline sheet rename, reroll confirmation, and portrait selection.</summary>
[World]
public class WorldCharCreationStatsController(
    AppArenaContent content,
    AppMenuHost host,
    AppCharCreationRenderer renderer,
    WorldCharCreationRuntime runtime,
    WorldCharCreationTransitions transitions,
    WorldCharCreationLifecycle wizardLifecycle)
{
    private const double AttrArrowDelayRetraces = 20.0;

    /// <summary>Handles the attribute rolling, bonus-point allocation, inline rename, and Keep/Reroll stage.</summary>
    public void UpdateAllocateStats(bool clicked)
    {
        if (HandleAllocateStatsOverlays(clicked))
            return;

        if (runtime.Edit.EditingSheetName)
        {
            UpdateInlineSheetNameEdit(clicked);
            return;
        }

        ApplyAttributeKeyboard();

        if (clicked && HandleAllocateStatsClick())
            return;

        if (host.Keyboard.IsKeyPressed(Keys.R)
            || host.Keyboard.IsKeyPressed(Keys.Enter)
            || host.Keyboard.IsKeyPressed(Keys.Escape))
            runtime.Flow.Overlay = CharCreationOverlayKind.StatsConfirmReroll;
    }

    /// <summary>Handles the 10-face portrait carousel and final confirmation before starting the game.</summary>
    public void UpdateSelectPortrait(bool clicked)
    {
        if (runtime.Flow.Overlay == CharCreationOverlayKind.PortraitIntro)
        {
            if (clicked || host.Keyboard.IsKeyPressed(Keys.Enter) || host.Keyboard.IsKeyPressed(Keys.Space))
            {
                if (clicked)
                    runtime.Flow.AwaitingMouseRelease = true;

                transitions.TransitionWithDissolve(() => runtime.Flow.Overlay = CharCreationOverlayKind.None);
            }

            return;
        }

        if (runtime.Flow.Overlay == CharCreationOverlayKind.PortraitConfirmFinal)
        {
            UpdateConfirmFinal(clicked);
            return;
        }

        var headHit = AppMenuHost.ContainsInclusive(CharCreationLayout.PortraitHeadRect, runtime.Flow.CursorPos);

        if (host.Keyboard.IsKeyPressed(Keys.Left) || (host.Mouse.IsSecondaryPressed() && headHit))
        {
            runtime.Draft.Identity.FaceIndex--;
            return;
        }

        if (host.Keyboard.IsKeyPressed(Keys.Right) || host.Keyboard.IsKeyPressed(Keys.F) || (clicked && headHit))
        {
            runtime.Draft.Identity.FaceIndex++;
            return;
        }

        if (host.Keyboard.IsKeyPressed(Keys.Enter)
            || host.Keyboard.IsKeyPressed(Keys.Escape)
            || (clicked && CharCreationLayout.IsDoneButtonHit(runtime.Flow.CursorPos)))
        {
            if (clicked)
                runtime.Flow.AwaitingMouseRelease = true;

            wizardLifecycle.CommitCharacter();
        }
    }

    private bool HandleAllocateStatsOverlays(bool clicked)
    {
        if (runtime.Flow.Overlay == CharCreationOverlayKind.StatsFirstTimeNote)
        {
            if (IsNoticeDismissed(clicked))
            {
                runtime.Sheet.AttrNoted = true;
                transitions.TransitionWithDissolve(() => runtime.Flow.Overlay = CharCreationOverlayKind.None);
            }

            return true;
        }

        if (runtime.Flow.Overlay == CharCreationOverlayKind.StatsSpendPointsNotice)
        {
            if (IsNoticeDismissed(clicked))
                transitions.TransitionWithDissolve(() => runtime.Flow.Overlay = CharCreationOverlayKind.None);

            return true;
        }

        if (runtime.Flow.Overlay == CharCreationOverlayKind.StatsConfirmReroll)
        {
            UpdateConfirmReroll(clicked);
            return true;
        }

        return false;
    }

    private bool IsNoticeDismissed(bool clicked)
    {
        var dismissed = clicked
            || host.Keyboard.IsKeyPressed(Keys.Enter)
            || host.Keyboard.IsKeyPressed(Keys.Space)
            || host.Keyboard.IsKeyPressed(Keys.Escape);

        if (dismissed && clicked)
            runtime.Flow.AwaitingMouseRelease = true;

        return dismissed;
    }

    private void ApplyAttributeKeyboard()
    {
        if (host.Keyboard.IsKeyPressedRepeated(Keys.Up) && runtime.Sheet.SelectedAttr > 0)
            runtime.Sheet.SelectedAttr--;
        else if (host.Keyboard.IsKeyPressedRepeated(Keys.Down) && runtime.Sheet.SelectedAttr < WorldPlayer.AttributeCount - 1)
            runtime.Sheet.SelectedAttr++;
        else ApplyAttributeHotkey();

        if (host.Keyboard.IsKeyPressedRepeated(Keys.Right)
            || host.Keyboard.IsKeyPressedRepeated(Keys.Equal)
            || host.Keyboard.IsKeyPressedRepeated(Keys.KeypadAdd))
            runtime.Draft.TryIncrementAttribute(runtime.Sheet.SelectedAttr);
        else if (host.Keyboard.IsKeyPressedRepeated(Keys.Left)
            || host.Keyboard.IsKeyPressedRepeated(Keys.Minus)
            || host.Keyboard.IsKeyPressedRepeated(Keys.KeypadSubtract))
            runtime.Draft.TryDecrementAttribute(runtime.Sheet.SelectedAttr);
    }

    private void ApplyAttributeHotkey()
    {
        if (host.Keyboard.IsKeyPressed(Keys.S))
            runtime.Sheet.SelectedAttr = 0;
        else if (host.Keyboard.IsKeyPressed(Keys.I))
            runtime.Sheet.SelectedAttr = 1;
        else if (host.Keyboard.IsKeyPressed(Keys.W))
            runtime.Sheet.SelectedAttr = 2;
        else if (host.Keyboard.IsKeyPressed(Keys.A))
            runtime.Sheet.SelectedAttr = 3;
        else if (host.Keyboard.IsKeyPressed(Keys.D))
            runtime.Sheet.SelectedAttr = 4;
        else if (host.Keyboard.IsKeyPressed(Keys.E))
            runtime.Sheet.SelectedAttr = 5;
        else if (host.Keyboard.IsKeyPressed(Keys.P))
            runtime.Sheet.SelectedAttr = 6;
        else if (host.Keyboard.IsKeyPressed(Keys.L))
            runtime.Sheet.SelectedAttr = 7;
    }

    private bool HandleAllocateStatsClick()
    {
        if (AppMenuHost.ContainsInclusive(CharCreationLayout.SheetNameEditRect, runtime.Flow.CursorPos))
        {
            runtime.Flow.AwaitingMouseRelease = true;
            runtime.Edit.EditingSheetName = true;
            runtime.Edit.PreEditSheetName = runtime.Draft.Identity.Name;
            runtime.Edit.NameCaret = runtime.Draft.Identity.Name.Length;
            CharCreationInputHelper.ResetCaretBlink(ref runtime.Edit);
            return true;
        }

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
        {
            if (AppMenuHost.ContainsInclusive(CharCreationLayout.GetAttrSelectRect(i), runtime.Flow.CursorPos))
                runtime.Sheet.SelectedAttr = i;
        }

        if (AppMenuHost.ContainsInclusive(CharCreationLayout.GetUpArrowRect(runtime.Sheet.SelectedAttr), runtime.Flow.CursorPos))
        {
            runtime.Sheet.PendingAttrClickDelta = 1;
            runtime.Sheet.PendingAttrClickTimer = AttrArrowDelayRetraces / ClassicPaletteFade.VgaRetraceHz;
            return false;
        }

        if (AppMenuHost.ContainsInclusive(CharCreationLayout.GetDownArrowRect(runtime.Sheet.SelectedAttr), runtime.Flow.CursorPos))
        {
            runtime.Sheet.PendingAttrClickDelta = -1;
            runtime.Sheet.PendingAttrClickTimer = AttrArrowDelayRetraces / ClassicPaletteFade.VgaRetraceHz;
            return false;
        }

        if (CharCreationLayout.IsDoneButtonHit(runtime.Flow.CursorPos))
        {
            runtime.Flow.AwaitingMouseRelease = true;
            runtime.Flow.Overlay = CharCreationOverlayKind.StatsConfirmReroll;
            return true;
        }

        return false;
    }

    private void UpdateInlineSheetNameEdit(bool clicked)
    {
        if (host.Keyboard.IsKeyPressed(Keys.Escape))
        {
            runtime.Draft.Identity.Name = runtime.Edit.PreEditSheetName ?? runtime.Draft.Identity.Name;
            runtime.Edit.EditingSheetName = false;
            return;
        }

        var current = runtime.Draft.Identity.Name;

        if (CharCreationInputHelper.ApplyLineEditInput(
            host.Keyboard, ref current, ref runtime.Edit.NameCaret, CharCreationInputHelper.MaxCharacterNameLength))
        {
            runtime.Draft.Identity.Name = current;
            CharCreationInputHelper.ResetCaretBlink(ref runtime.Edit);
        }

        var commit = host.Keyboard.IsKeyPressed(Keys.Enter)
            || (clicked && !AppMenuHost.ContainsInclusive(CharCreationLayout.SheetNameEditRect, runtime.Flow.CursorPos));

        if (!commit)
            return;

        if (string.IsNullOrWhiteSpace(runtime.Draft.Identity.Name))
            runtime.Draft.Identity.Name = runtime.Edit.PreEditSheetName ?? runtime.Draft.Identity.Name;
        else runtime.Draft.Identity.Name = runtime.Draft.Identity.Name.Trim();

        runtime.Edit.EditingSheetName = false;
    }

    private void UpdateConfirmReroll(bool clicked)
    {
        var keys = content.Catalog.Tables.Domains.UiScreens.CharCreation.Menus.Reroll.Keys;
        var rects = renderer.LastMenuRects;
        var saveClicked = clicked && rects.Length > 0 && AppMenuHost.ContainsInclusive(rects[0], runtime.Flow.CursorPos);
        var rerollClicked = clicked && rects.Length > 1 && AppMenuHost.ContainsInclusive(rects[1], runtime.Flow.CursorPos);

        if (host.Keyboard.IsKeyPressed(Keys.Escape) || host.Mouse.IsSecondaryPressed())
        {
            transitions.TransitionWithDissolve(() => runtime.Flow.Overlay = CharCreationOverlayKind.None);
            return;
        }

        if (CharCreationInputHelper.IsCharHotkeyPressed(host.Keyboard, keys[1]) || rerollClicked)
        {
            if (clicked)
                runtime.Flow.AwaitingMouseRelease = true;

            transitions.TransitionWithDissolve(() =>
            {
                wizardLifecycle.RollStats();
                runtime.Sheet.SelectedAttr = 0;
                runtime.Flow.Overlay = CharCreationOverlayKind.None;
            });
            return;
        }

        if (CharCreationInputHelper.IsCharHotkeyPressed(host.Keyboard, keys[0])
            || host.Keyboard.IsKeyPressed(Keys.Enter)
            || saveClicked)
            CommitOrWarnUnspentBonus(clicked);
    }

    private void CommitOrWarnUnspentBonus(bool clicked)
    {
        if (clicked)
            runtime.Flow.AwaitingMouseRelease = true;

        if (runtime.Draft.BonusPoints > 0)
        {
            transitions.DissolveOutToBackdrop(
                () => transitions.DissolveInFromBackdrop(() => runtime.Flow.Overlay = CharCreationOverlayKind.StatsSpendPointsNotice),
                false);
            return;
        }

        transitions.DissolveOutToBackdrop(() => transitions.DissolveInFromBackdrop(() =>
        {
            runtime.Flow.Stage = CharCreationStage.SelectPortrait;
            runtime.Flow.Overlay = CharCreationOverlayKind.PortraitIntro;
        }), true);
    }

    private void UpdateConfirmFinal(bool clicked)
    {
        var keys = content.Catalog.Tables.Domains.UiScreens.CharCreation.Menus.Confirm.Keys;
        var rects = renderer.LastMenuRects;
        var yesClicked = clicked && rects.Length > 0 && AppMenuHost.ContainsInclusive(rects[0], runtime.Flow.CursorPos);
        var noClicked = clicked && rects.Length > 1 && AppMenuHost.ContainsInclusive(rects[1], runtime.Flow.CursorPos);

        if (CharCreationInputHelper.IsCharHotkeyPressed(host.Keyboard, keys[1])
            || host.Keyboard.IsKeyPressed(Keys.Escape)
            || host.Mouse.IsSecondaryPressed()
            || noClicked)
        {
            if (clicked)
                runtime.Flow.AwaitingMouseRelease = true;

            transitions.TransitionWithDissolve(() => runtime.Flow.Overlay = CharCreationOverlayKind.None);
            return;
        }

        if (CharCreationInputHelper.IsCharHotkeyPressed(host.Keyboard, keys[0])
            || host.Keyboard.IsKeyPressed(Keys.Enter)
            || yesClicked)
        {
            if (clicked)
                runtime.Flow.AwaitingMouseRelease = true;

            wizardLifecycle.CommitCharacter();
        }
    }
}
