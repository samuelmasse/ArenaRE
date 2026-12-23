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
    private const double AttrArrowDelayRetraces = 20.0;
    private static readonly string[] YesNoOptions = ["Yes", "No"];

    private readonly CharSheetRuntime runtime = new();

    /// <inheritdoc />
    public bool IsTextEntryActive => runtime.NameEdit.IsEditing || page2.IsSpellRenameActive;

    /// <summary>Gets whether the Character Sheet is running a VGA palette upload or fade.</summary>
    public bool IsFading => runtime.Fade.IsFading || runtime.Fade.IsFadingOut;

    /// <summary>Gets whether the Character Sheet is fading, dissolving, or waiting on a delayed attribute arrow click.</summary>
    public bool IsTransitioning => IsFading || page2.IsTransitioning || runtime.AttrDelay.PendingTimer > 0.0;
    /// <summary>Gets whether Page 2 (Equipment/Spellbook) was entered while this screen was open.</summary>
    public bool VisitedEquipmentPage => runtime.Page.VisitedEquipmentPage;
    /// <summary>Gets the mutable character sheet runtime state for Modern UI binding.</summary>
    public CharSheetRuntime Runtime => runtime;
    /// <summary>Gets the active level-up bonus point allocator.</summary>
    public WorldLevelUpAllocator LevelUp => levelUp;
    /// <summary>Gets the active world session.</summary>
    public WorldSession Session => session;
    /// <summary>Gets the formatted Quest &amp; Staff of Chaos summary text.</summary>
    public string BuildQuestProgressText() => page2.BuildQuestProgressText();
    /// <summary>Equips/unequips an inventory row or selects a spell row from Modern UI.</summary>
    public void ModernActivateRow(bool showSpells, int row) => page2.ModernActivateRow(runtime, showSpells, row);
    /// <summary>Uses an inventory item row from Modern UI.</summary>
    public void ModernUseRow(int row) => page2.ModernUseRow(runtime, row, ConfigureLevelUpBonus);
    /// <summary>Requests dropping an inventory item row from Modern UI.</summary>
    public void ModernRequestDropRow(int row) => page2.ModernRequestDropRow(runtime, row);
    /// <summary>Opens the inspection modal for a row from Modern UI.</summary>
    public void ModernInspectRow(bool showSpells, int row) => runtime.Modal.ModalMessage = page2.ModernInspectRow(runtime, showSpells, row);
    /// <summary>Resolves the pending drop confirmation dialog from Modern UI.</summary>
    public void ModernConfirmDrop(bool confirm) => page2.ModernConfirmDrop(runtime, confirm);
    /// <summary>Dismisses any active modal notice on the Character Sheet.</summary>
    public void ModernDismissModal() => runtime.Modal.ModalMessage = null;
    /// <summary>Starts inline character name editing from Modern UI.</summary>
    public void ModernBeginRename() => runtime.NameEdit = CharSheetNameEditor.Begin(session.Player.Identity.Name);
    /// <summary>Commits the active inline character rename from Modern UI.</summary>
    public void ModernCommitRename()
    {
        var trimmed = (runtime.NameEdit.DraftName ?? string.Empty).Trim();

        if (trimmed.Length > 0)
            session.Player.Identity.Name = trimmed;

        runtime.NameEdit.IsEditing = false;
    }
    /// <summary>Cancels the active inline character rename from Modern UI.</summary>
    public void ModernCancelRename() => runtime.NameEdit.IsEditing = false;
    /// <summary>Closes the Character Sheet (validating spent level-up bonus points) and resumes gameplay.</summary>
    public void ModernClose() => TryCloseCharSheet();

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
        runtime.AttrDelay = default;
        var pendingInitial = runtime.Modal.PendingInitialBonusPoints;
        runtime.Modal = new() { PendingDropSlot = -1 };
        runtime.PanelLines.Clear();
        page2.ResetSubscreenState();
        session.Player.Pack.SortInventory();
        page2.RebuildQuestLines(runtime);

        if (pendingInitial == QuestRules.OghmaBonusAttributePoints)
        {
            session.State.Flags.CharSheetPointsOffered = false;

            if (!session.Player.Attributes.AreAllBaseAttributesMaxed())
            {
                var cursorX = Math.Clamp(host.CursorPosition.X, 0, ClassicFramebuffer.Width - 1);
                var preOverrideRolls = cursorX == 0 ? 0x10000 : cursorX;

                for (var i = 0; i < preOverrideRolls; i++)
                    session.Rng.RollExclusive(4);
            }
        }

        if (pendingInitial > 0)
            StartLevelUpAllocation(pendingInitial);

        var skipInitialDraw = !host.IsModernUiActive
            && !host.Overlay.IsModernUiOwningScreen
            && levelUp.InLevelUpMode
            && session.State.Flags.CharSheetPointsOffered;
        runtime.Page.SkipInitialSheetDraw = skipInitialDraw;
        runtime.Page.HasRedrawnMinimalText = false;

        if (host.IsModernUiActive || skipInitialDraw)
            runtime.Fade.Reset();
        else runtime.Fade.StartFadeIn(1, ClassicPaletteFade.FastFadeRetraces);
    }

    /// <inheritdoc />
    public override void Unload()
    {
        if (levelUp.InLevelUpMode)
            levelUp.FinalizeAllocation(false);

        page2.ResetSubscreenState();
        runtime.Page.IsLoaded = false;
    }

    /// <inheritdoc />
    public override void Update(double delta)
    {
        runtime.CursorPos = page2.ResolveCursorPos(host.CursorPosition);
        CharSheetNameEditor.UpdateBlink(delta, ref runtime.NameEdit);

        var wasFading = runtime.Fade.IsFading || runtime.Fade.IsFadingOut;
        runtime.Fade.Update(delta);

        if (wasFading || runtime.Fade.IsFading || runtime.Fade.IsFadingOut)
            return;

        if (page2.UpdateDissolve(delta))
            return;

        if (StepPendingAttrClick(delta))
            return;

        if (host.IsOverlayCapturingInput)
            return;

        if (host.Overlay.IsModernUiOwningScreen)
        {
            if (runtime.NameEdit.IsEditing)
                UpdateNameInlineEdit(false, false);

            return;
        }

        var clicked = host.CanAcceptRawClick && host.Mouse.IsMainPressed();
        var mainHeld = host.CanAcceptRawClick && host.Mouse.IsMainDown();
        var rightClicked = host.CanAcceptRawClick && host.Mouse.IsSecondaryPressed();

        if (page2.IsSpellbookOpen)
        {
            page2.UpdateSpellbook(runtime, clicked, rightClicked);
            return;
        }

        if (!string.IsNullOrEmpty(runtime.Modal.ConfirmPrompt))
        {
            page2.UpdateConfirmDialog(runtime, clicked, rightClicked, () => DrawPixels(true, false), DrawPixelsWithoutConfirm);
            return;
        }

        if (!string.IsNullOrEmpty(runtime.Modal.ModalMessage))
        {
            var controls = host.Controls;
            var dismissed = clicked
                || rightClicked
                || controls.MenuCancel.WasPressed
                || controls.MenuConfirm.WasPressed
                || controls.MenuAdvance.WasPressed;

            if (dismissed)
            {
                if (runtime.Modal.ModalTextColor != 0)
                    page2.DismissModalWithDissolve(runtime, () => DrawPixels(true, false), DrawPixelsWithoutModal);
                else
                {
                    runtime.Modal.ModalMessage = null;
                    runtime.Modal.ModalTextColor = 0;
                }
            }

            return;
        }

        if (runtime.Page.Page == 0)
            UpdatePage1(clicked, rightClicked, mainHeld);
        else
        {
            page2.UpdatePage2(
                runtime,
                clicked,
                rightClicked,
                ConfigureLevelUpBonus,
                () => DrawPixels(true, false),
                () => DrawPixels(true, false));
        }
    }

    /// <summary>Draws the character sheet and paperdoll directly into the classic framebuffer without presenting.</summary>
    public void ModernDrawPixels() => DrawPixels(false, false);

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

        var modern = host.Overlay.IsModernUiOwningScreen;

        if (!modern && page2.TryRenderSubscreen(screen, runtime.Fade, runtime.CursorPos, !runtime.Fade.IsFadingIn))
            return;

        if (!modern && !host.IsModernUiActive && runtime.Page.SkipInitialSheetDraw)
        {
            RenderSkippedSetupFrame(screen);
            return;
        }

        var drawCursor = !modern && !runtime.Fade.IsFadingIn && !runtime.Page.HideCursorDuringHold && !page2.HideCursorForPanel;
        var hideLvlUp = !modern && levelUp.InLevelUpMode && runtime.Fade.IsFadingIn;
        DrawPixels(drawCursor, hideLvlUp);
        host.Presenter.Present(screen, runtime.Fade);
    }

    private void RenderSkippedSetupFrame(ClassicFramebuffer screen)
    {
        Span<byte> blackPal = stackalloc byte[ArenaPalette.RawByteCount];
        screen.SetPaletteRgb6(blackPal);
        screen.Clear(0);

        var drawCursor = !runtime.Page.HideCursorDuringHold;

        if (runtime.Page.HasRedrawnMinimalText || !string.IsNullOrEmpty(runtime.Modal.ModalMessage))
        {
            var ctx = BuildRenderContext(drawCursor, false);
            renderer.RenderMinimalLevelUpText(in ctx, runtime.Page.HasRedrawnMinimalText);
        }
        else if (drawCursor)
            host.Ui.DrawCursor(screen, runtime.CursorPos);

        host.Presenter.Present(screen, runtime.Fade);
    }

    private void DrawPixels(bool drawCursor, bool hideLevelUpOverlay)
    {
        var ctx = BuildRenderContext(drawCursor, hideLevelUpOverlay);
        renderer.Render(in ctx);
    }

    private void DrawPixelsWithoutConfirm()
    {
        var savedPrompt = runtime.Modal.ConfirmPrompt;
        runtime.Modal.ConfirmPrompt = null;
        DrawPixels(false, false);
        runtime.Modal.ConfirmPrompt = savedPrompt;
    }

    private void DrawPixelsWithoutModal()
    {
        var savedMsg = runtime.Modal.ModalMessage;
        var savedColor = runtime.Modal.ModalTextColor;
        runtime.Modal.ModalMessage = null;
        runtime.Modal.ModalTextColor = 0;
        DrawPixels(true, false);
        runtime.Modal.ModalMessage = savedMsg;
        runtime.Modal.ModalTextColor = savedColor;
    }

    private CharSheetRenderContext BuildRenderContext(bool drawCursor, bool hideLevelUpOverlay)
    {
        var page = runtime.Page;
        var modal = runtime.Modal;
        var edit = runtime.NameEdit;
        return new(
            new(
                page.Page,
                page.ShowSpells,
                page.SelectedRow,
                page.Scroll,
                runtime.CursorPos,
                drawCursor,
                hideLevelUpOverlay,
                page.ReturnedFromSpellbook),
            new(levelUp.BonusPoints, levelUp.InLevelUpMode, page.SelectedAttr),
            new(edit.IsEditing, edit.DraftName, edit.CaretPos, edit.CursorBlinkOn),
            new(
                runtime.PanelLines.Count > 0 ? runtime.PanelLines : null,
                modal.PanelFirstLineColor,
                modal.PanelBodyColor,
                modal.ModalMessage,
                modal.ModalTextColor,
                modal.ConfirmPrompt,
                !string.IsNullOrEmpty(modal.ConfirmPrompt) ? YesNoOptions : null,
                page2.ConfirmOpenedCursorPos,
                runtime.QuestLines));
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

    private void UpdatePage1(bool clicked, bool rightClicked, bool mainHeld)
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

        var controls = host.Controls;
        var closePressed = controls.MenuCancel.WasPressed
            || controls.MenuTab.WasPressed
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
            UpdateLevelUpControls(clicked, mainHeld);
    }

    private void UpdateLevelUpControls(bool clicked, bool mainHeld)
    {
        ref var page = ref runtime.Page;
        var controls = host.Controls;
        var nav = controls.MenuNavigate.DigitalStep;
        var adj = controls.MenuAdjust.DigitalStep;

        if (nav.Y < 0 && page.SelectedAttr > 0)
            page.SelectedAttr--;
        else if (nav.Y > 0 && page.SelectedAttr < WorldPlayer.AttributeCount - 1)
            page.SelectedAttr++;
        else if (nav.X > 0 || adj > 0)
            levelUp.TrySpendPoint(page.SelectedAttr);
        else if (nav.X < 0 || adj < 0)
            levelUp.TryUndoPoint(page.SelectedAttr);

        if (!host.IsModernUiActive && host.Keyboard.IsKeyPressed(Keys.Space))
        {
            var arrowsMidY = CharSheetLayout.GetUpArrowRect(page.SelectedAttr).Max.Y;
            runtime.AttrDelay.PendingDelta = runtime.CursorPos.Y <= arrowsMidY ? 1 : -1;
            runtime.AttrDelay.PendingTimer = AttrArrowDelayRetraces / ClassicPaletteFade.VgaRetraceHz;
            return;
        }

        var arrowTrigger = clicked || (!host.IsModernUiActive && mainHeld);

        if (!arrowTrigger)
            return;

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
        {
            if (AppMenuHost.ContainsInclusive(CharSheetLayout.GetAttrSelectRect(i), runtime.CursorPos))
            {
                page.SelectedAttr = i;
                break;
            }
        }

        if (AppMenuHost.ContainsInclusive(CharSheetLayout.GetUpArrowRect(page.SelectedAttr), runtime.CursorPos))
        {
            if (host.IsModernUiActive)
            {
                levelUp.TrySpendPoint(page.SelectedAttr);
            }
            else
            {
                runtime.AttrDelay.PendingDelta = 1;
                runtime.AttrDelay.PendingTimer = AttrArrowDelayRetraces / ClassicPaletteFade.VgaRetraceHz;
            }
        }
        else if (AppMenuHost.ContainsInclusive(CharSheetLayout.GetDownArrowRect(page.SelectedAttr), runtime.CursorPos))
        {
            if (host.IsModernUiActive)
            {
                levelUp.TryUndoPoint(page.SelectedAttr);
            }
            else
            {
                runtime.AttrDelay.PendingDelta = -1;
                runtime.AttrDelay.PendingTimer = AttrArrowDelayRetraces / ClassicPaletteFade.VgaRetraceHz;
            }
        }
    }

    private bool StepPendingAttrClick(double delta)
    {
        if (runtime.AttrDelay.PendingTimer <= 0.0)
            return false;

        runtime.AttrDelay.PendingTimer -= Math.Max(0.0, delta);

        if (runtime.AttrDelay.PendingTimer <= 1e-9)
        {
            runtime.AttrDelay.PendingTimer = 0.0;
            var clickDelta = runtime.AttrDelay.PendingDelta;
            runtime.AttrDelay.PendingDelta = 0;

            var prevBonus = levelUp.BonusPoints;

            if (clickDelta > 0)
                levelUp.TrySpendPoint(runtime.Page.SelectedAttr);
            else if (clickDelta < 0)
                levelUp.TryUndoPoint(runtime.Page.SelectedAttr);

            if (levelUp.BonusPoints != prevBonus && runtime.Page.SkipInitialSheetDraw)
                runtime.Page.HasRedrawnMinimalText = true;
        }

        return true;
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

        if (host.IsModernUiActive || host.Overlay.IsModernUiOwningScreen)
        {
            if (levelUp.InLevelUpMode)
                session.State.Flags.CharSheetPointsOffered = true;

            var (deferredFatigue, deferredSp) = levelUp.FinalizeAllocation(levelUp.InLevelUpMode);

            if (deferredFatigue.HasValue)
                handoff.PendingPostLevelUpFatigueRestore = deferredFatigue.Value;

            if (deferredSp.HasValue)
                handoff.PendingPostLevelUpSpRestore = deferredSp.Value;

            page2.MarkDroppedPilesOnMap();
            lifecycle.ResumeCurrentLevel();
            return;
        }

        if (levelUp.InLevelUpMode)
        {
            session.State.Flags.CharSheetPointsOffered = true;

            if (runtime.Page.SkipInitialSheetDraw)
                runtime.Page.HideCursorDuringHold = true;

            Span<byte> blackPal = stackalloc byte[ArenaPalette.RawByteCount];
            runtime.Fade.StartDirectUpload(host.Screen.PaletteRgb6, blackPal, () =>
            {
                var (deferredFatigue, deferredSp) = levelUp.FinalizeAllocation(true);

                if (deferredFatigue.HasValue)
                    handoff.PendingPostLevelUpFatigueRestore = deferredFatigue.Value;

                if (deferredSp.HasValue)
                    handoff.PendingPostLevelUpSpRestore = deferredSp.Value;

                handoff.SkipHudBarsOnNextResume = true;
                page2.MarkDroppedPilesOnMap();
                lifecycle.ResumeCurrentLevel();
            });
            return;
        }

        levelUp.FinalizeAllocation(false);
        handoff.PreserveHudPortraitOnNextResume = true;
        handoff.SkipHudBarsOnNextResume = true;
        runtime.Fade.StartFadeOut(() =>
        {
            runtime.Page.ShowClearedBlack = true;
            runtime.Fade.StartBlackHold(
                ClassicPaletteFade.FastFadeRetraces,
                () =>
                {
                    page2.MarkDroppedPilesOnMap();
                    lifecycle.ResumeCurrentLevel();
                });
        }, ClassicPaletteFade.DefaultFadeOutSteps, ClassicPaletteFade.FastFadeRetraces);
    }
}
