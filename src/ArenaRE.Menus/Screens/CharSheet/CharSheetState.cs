namespace ArenaRE;

/// <summary>Interactive 2-page Character Sheet state handling stats, inline rename, level-up allocation, and equipment/spells.</summary>
[Level]
public class CharSheetState(
    AppMenuHost host,
    AppScreenHandoffState handoff,
    AppWorldLifecycle lifecycle,
    WorldSession session,
    WorldLevelUpAllocator levelUp,
    LevelCharSheetPage2Controller page2,
    LevelCharSheetRenderer renderer) : State, ITextEntryScreen
{
    private static readonly string[] YesNoOptions = ["Yes", "No"];

    private readonly CharSheetRuntime runtime = new();

    /// <inheritdoc />
    public bool IsTextEntryActive => runtime.NameEdit.IsEditing;

    /// <summary>Gets whether the Character Sheet is running a VGA palette upload or fade.</summary>
    public bool IsFading => runtime.Fade.IsFading || runtime.Fade.IsFadingOut;

    /// <summary>Configures bonus attribute points for level-up allocation or Oghma Infinium bonus points.</summary>
    public void ConfigureLevelUpBonus(int bonusPoints)
    {
        var clamped = Math.Max(0, bonusPoints);

        if (clamped == 0)
            return;

        if (!runtime.Page.IsLoaded)
        {
            runtime.Modal.PendingInitialBonusPoints += clamped;
            return;
        }

        StartLevelUpAllocation(clamped);
    }

    /// <inheritdoc />
    public override void Load()
    {
        runtime.Page = new() { IsLoaded = true };
        runtime.CursorPos = new(160, 100);
        runtime.NameEdit = new() { DraftName = string.Empty };
        var pendingInitial = runtime.Modal.PendingInitialBonusPoints;
        runtime.Modal = new() { PendingDropSlot = -1 };
        runtime.PanelLines.Clear();
        session.Player.Pack.SortInventory();
        page2.RebuildQuestLines(runtime);

        if (pendingInitial > 0)
            StartLevelUpAllocation(pendingInitial);

        runtime.Fade.StartFadeIn(1, ClassicPaletteFade.FastFadeRetraces);
    }

    /// <inheritdoc />
    public override void Unload()
    {
        if (levelUp.InLevelUpMode)
            levelUp.FinalizeAllocation(false);

        runtime.Page.IsLoaded = false;
    }

    /// <inheritdoc />
    public override void Update(double delta)
    {
        runtime.CursorPos = host.CursorPosition;
        CharSheetNameEditor.UpdateBlink(delta, ref runtime.NameEdit);

        var wasFading = runtime.Fade.IsFading || runtime.Fade.IsFadingOut;
        runtime.Fade.Update(delta);

        if (wasFading || runtime.Fade.IsFading || runtime.Fade.IsFadingOut)
            return;

        if (host.IsOverlayCapturingInput)
            return;

        var clicked = host.CanAcceptRawClick && host.Mouse.IsMainPressed();
        var rightClicked = host.CanAcceptRawClick && host.Mouse.IsSecondaryPressed();

        if (!string.IsNullOrEmpty(runtime.Modal.ConfirmPrompt))
        {
            page2.UpdateConfirmDialog(runtime, clicked, rightClicked);
            return;
        }

        if (!string.IsNullOrEmpty(runtime.Modal.ModalMessage))
        {
            var dismissed = clicked
                || rightClicked
                || host.Keyboard.IsKeyPressed(Keys.Escape)
                || host.Keyboard.IsKeyPressed(Keys.Enter)
                || host.Keyboard.IsKeyPressed(Keys.Space);

            if (dismissed)
                runtime.Modal.ModalMessage = null;

            return;
        }

        if (runtime.Page.Page == 0)
            UpdatePage1(clicked, rightClicked);
        else page2.UpdatePage2(runtime, clicked, rightClicked, ConfigureLevelUpBonus);
    }

    /// <inheritdoc />
    public override void Render()
    {
        var screen = host.Screen;

        if (runtime.Page.ShowClearedBlack)
        {
            screen.Clear(0);
            host.Presenter.Present(screen, runtime.Fade);
            return;
        }

        var page = runtime.Page;
        var modal = runtime.Modal;
        var edit = runtime.NameEdit;
        var ctx = new CharSheetRenderContext(
            new(
                page.Page,
                page.ShowSpells,
                page.SelectedRow,
                page.Scroll,
                runtime.CursorPos,
                !runtime.Fade.IsFadingIn && !page.HideCursorDuringHold,
                levelUp.InLevelUpMode && runtime.Fade.IsFadingIn),
            new(levelUp.BonusPoints, levelUp.InLevelUpMode, page.SelectedAttr),
            new(edit.IsEditing, edit.DraftName, edit.CaretPos, edit.CursorBlinkOn),
            new(
                runtime.PanelLines.Count > 0 ? runtime.PanelLines : null,
                modal.PanelFirstLineColor,
                modal.PanelBodyColor,
                modal.ModalMessage,
                modal.ConfirmPrompt,
                !string.IsNullOrEmpty(modal.ConfirmPrompt) ? YesNoOptions : null,
                runtime.QuestLines));
        renderer.Render(in ctx);
        host.Presenter.Present(screen, runtime.Fade);
    }

    private void StartLevelUpAllocation(int bonusPoints)
    {
        if (!levelUp.BeginOrAdd(bonusPoints))
            return;

        runtime.Page.Page = 0;
        runtime.Page.SelectedAttr = 0;
        runtime.Modal.ModalMessage = null;
        runtime.Modal.ConfirmPrompt = null;
        runtime.PanelLines.Clear();
    }

    private void UpdatePage1(bool clicked, bool rightClicked)
    {
        if (runtime.NameEdit.IsEditing)
        {
            UpdateNameInlineEdit(clicked, rightClicked);
            return;
        }

        if (clicked && AppMenuHost.ContainsInclusive(CharSheetLayout.NameEditRect, runtime.CursorPos))
        {
            runtime.NameEdit = CharSheetNameEditor.Begin(session.Player.Identity.Name);
            return;
        }

        var closePressed = host.Keyboard.IsKeyPressed(Keys.Escape)
            || host.Keyboard.IsKeyPressed(Keys.Tab)
            || rightClicked
            || (clicked && AppMenuHost.ContainsInclusive(CharSheetLayout.P1DoneRect, runtime.CursorPos));

        if (closePressed)
        {
            TryCloseCharSheet();
            return;
        }

        var nextPressed = host.Keyboard.IsKeyPressed(Keys.N)
            || (!levelUp.InLevelUpMode && clicked && AppMenuHost.ContainsInclusive(CharSheetLayout.P1NextPageRect, runtime.CursorPos));

        if (nextPressed)
        {
            if (levelUp.InLevelUpMode)
            {
                if (!VerifyAllBonusPointsSpent())
                    return;

                levelUp.FinalizeAllocation(false);
            }

            page2.EnterPage2(runtime);
            return;
        }

        if (levelUp.InLevelUpMode)
            UpdateLevelUpControls(clicked);
    }

    private void UpdateLevelUpControls(bool clicked)
    {
        ref var page = ref runtime.Page;

        if (host.Keyboard.IsKeyPressedRepeated(Keys.Up) && page.SelectedAttr > 0)
            page.SelectedAttr--;
        else if (host.Keyboard.IsKeyPressedRepeated(Keys.Down) && page.SelectedAttr < WorldPlayer.AttributeCount - 1)
            page.SelectedAttr++;
        else if (host.Keyboard.IsKeyPressedRepeated(Keys.Right) || host.Keyboard.IsKeyPressedRepeated(Keys.Equal))
            levelUp.TrySpendPoint(page.SelectedAttr);
        else if (host.Keyboard.IsKeyPressedRepeated(Keys.Left) || host.Keyboard.IsKeyPressedRepeated(Keys.Minus))
            levelUp.TryUndoPoint(page.SelectedAttr);

        if (!clicked)
            return;

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
        {
            if (AppMenuHost.ContainsInclusive(CharSheetLayout.GetAttrSelectRect(i), runtime.CursorPos))
                page.SelectedAttr = i;
        }

        if (AppMenuHost.ContainsInclusive(CharSheetLayout.GetUpArrowRect(page.SelectedAttr), runtime.CursorPos))
            levelUp.TrySpendPoint(page.SelectedAttr);
        else if (AppMenuHost.ContainsInclusive(CharSheetLayout.GetDownArrowRect(page.SelectedAttr), runtime.CursorPos))
            levelUp.TryUndoPoint(page.SelectedAttr);
    }

    private void UpdateNameInlineEdit(bool clicked, bool rightClicked)
    {
        if (host.Keyboard.IsKeyPressed(Keys.Escape) || rightClicked)
        {
            runtime.NameEdit.IsEditing = false;
            return;
        }

        var commit = host.Keyboard.IsKeyPressed(Keys.Enter)
            || (clicked && !AppMenuHost.ContainsInclusive(CharSheetLayout.NameEditRect, runtime.CursorPos));

        if (commit)
        {
            var trimmed = (runtime.NameEdit.DraftName ?? string.Empty).Trim();

            if (trimmed.Length > 0)
                session.Player.Identity.Name = trimmed;

            runtime.NameEdit.IsEditing = false;
            return;
        }

        CharSheetNameEditor.ApplyKeyEdits(host.Keyboard, ref runtime.NameEdit);
    }

    private bool VerifyAllBonusPointsSpent()
    {
        if (levelUp.VerifyAllPointsSpent(out var notice))
            return true;

        runtime.Modal.ModalMessage = notice;
        return false;
    }

    private void TryCloseCharSheet()
    {
        if (!VerifyAllBonusPointsSpent())
            return;

        if (levelUp.InLevelUpMode)
        {
            Span<byte> blackPal = stackalloc byte[ArenaPalette.RawByteCount];
            runtime.Fade.StartDirectUpload(host.Screen.PaletteRgb6, blackPal, () =>
            {
                var deferredFatigue = levelUp.FinalizeAllocation(true);

                if (deferredFatigue.HasValue)
                    handoff.PendingPostLevelUpFatigueRestore = deferredFatigue.Value;

                handoff.SkipHudBarsOnNextResume = true;
                lifecycle.ResumeCurrentLevel();
            });
            return;
        }

        levelUp.FinalizeAllocation(false);
        runtime.Fade.StartFadeOut(() =>
        {
            runtime.Page.ShowClearedBlack = true;
            runtime.Fade.StartBlackHold(ClassicPaletteFade.FastFadeRetraces, lifecycle.ResumeCurrentLevel);
        }, ClassicPaletteFade.DefaultFadeOutSteps, ClassicPaletteFade.FastFadeRetraces);
    }
}
