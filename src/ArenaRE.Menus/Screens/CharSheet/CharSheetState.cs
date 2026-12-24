namespace ArenaRE;

/// <summary>Interactive 2-page Character Sheet state handling stats, inline rename, level-up allocation, and equipment/spells.</summary>
[Level]
public class CharSheetState(
    AppMenuHost host,
    WorldSession session,
    WorldLevelUpAllocator levelUp,
    LevelCharSheetPage1Controller page1,
    LevelCharSheetPage2Controller page2,
    LevelCharSheetRenderer renderer) : State, ITextEntryScreen
{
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
    public void ModernDismissModal()
    {
        runtime.Modal.ModalMessage = null;
        runtime.Modal.ModalTextColor = 0;
        runtime.Modal.ModalIsSpecialItemPopup = false;
    }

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
    public void ModernClose() => page1.TryCloseCharSheet(runtime);

    /// <summary>Configures bonus attribute points for level-up allocation or Oghma Infinium bonus points.</summary>
    public void ConfigureLevelUpBonus(int bonusPoints)
    {
        var clamped = Math.Max(0, bonusPoints);

        if (clamped == 0)
            return;

        if (!runtime.Page.Display.IsLoaded)
        {
            runtime.Modal.PendingInitialBonusPoints += clamped;
            return;
        }

        page1.StartLevelUpAllocation(runtime, clamped);
    }

    /// <inheritdoc />
    public override void Load()
    {
        runtime.Page = new() { Display = new() { IsLoaded = true } };
        runtime.CursorPos = new(160, 100);
        runtime.NameEdit = new() { DraftName = string.Empty };
        runtime.AttrDelay = default;
        var pendingInitial = runtime.Modal.PendingInitialBonusPoints;
        runtime.Modal = new() { PendingDropSlot = -1 };
        runtime.PanelLines.Clear();
        page2.ResetSubscreenState();
        session.Player.Pack.SortInventory();
        page2.RebuildQuestLines(runtime);
        page1.InitializeLoadBonus(runtime, pendingInitial);

        var skipInitialDraw = !host.IsModernUiActive
            && !host.Overlay.IsModernUiOwningScreen
            && levelUp.InLevelUpMode
            && session.State.Flags.CharSheetPointsOffered;
        runtime.Page.Display.SkipInitialSheetDraw = skipInitialDraw;
        runtime.Page.Display.HasRedrawnMinimalText = false;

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
        runtime.Page.Display.IsLoaded = false;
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

        if (page2.UpdateDissolve(delta) || page1.StepPendingAttrClick(runtime, delta) || host.IsOverlayCapturingInput)
            return;

        if (host.Overlay.IsModernUiOwningScreen)
        {
            if (runtime.NameEdit.IsEditing)
                page1.UpdateNameInlineEdit(runtime, false, false);

            return;
        }

        var clicked = host.CanAcceptRawClick && host.Mouse.IsMainPressed();
        var mainHeld = host.CanAcceptRawClick && host.Mouse.IsMainDown();
        var rightClicked = host.CanAcceptRawClick && host.Mouse.IsSecondaryPressed();
        UpdateActiveView(clicked, rightClicked, mainHeld);
    }

    /// <summary>Draws the character sheet and paperdoll directly into the classic framebuffer without presenting.</summary>
    public void ModernDrawPixels() => DrawPixels(false, false);

    /// <inheritdoc />
    public override void Render()
    {
        var screen = host.Screen;

        if (runtime.Page.Display.ShowClearedBlack)
        {
            screen.Clear(0);
            host.Presenter.Present(screen, runtime.Fade);
            return;
        }

        var modern = host.Overlay.IsModernUiOwningScreen;

        if (!modern && page2.TryRenderSubscreen(screen, runtime.Fade, runtime.CursorPos, !runtime.Fade.IsFadingIn))
            return;

        if (!modern && !host.IsModernUiActive && runtime.Page.Display.SkipInitialSheetDraw)
        {
            RenderSkippedSetupFrame(screen);
            return;
        }

        var drawCursor = !modern
            && !runtime.Fade.IsFadingIn
            && !runtime.Page.Display.HideCursorDuringHold
            && !page2.HideCursorForPanel
            && !runtime.Modal.ModalIsSpecialItemPopup;
        var hideLvlUp = !modern && levelUp.InLevelUpMode && runtime.Fade.IsFadingIn;
        DrawPixels(drawCursor, hideLvlUp);
        host.Presenter.Present(screen, runtime.Fade);
    }

    private void UpdateActiveView(bool clicked, bool rightClicked, bool mainHeld)
    {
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
            UpdateModalNoticeDismiss(clicked, rightClicked);
            return;
        }

        if (runtime.Page.Page == 0)
            page1.UpdatePage1(runtime, clicked, rightClicked, mainHeld);
        else
        {
            page2.UpdatePage2(
                runtime,
                clicked,
                rightClicked,
                ConfigureLevelUpBonus,
                () => DrawPixels(true, false),
                () => DrawPixels(true, false),
                () => DrawPixels(false, false));
        }
    }

    private void UpdateModalNoticeDismiss(bool clicked, bool rightClicked)
    {
        var controls = host.Controls;
        var dismissed = clicked
            || rightClicked
            || controls.MenuCancel.WasPressed
            || controls.MenuConfirm.WasPressed
            || controls.MenuAdvance.WasPressed;

        if (!dismissed)
            return;

        if (runtime.Modal.ModalIsSpecialItemPopup)
            page2.DismissModalWithDissolve(runtime, () => DrawPixels(false, false), DrawPixelsWithoutModalNoCursor);
        else if (runtime.Modal.ModalTextColor != 0)
            page2.DismissModalWithDissolve(runtime, () => DrawPixels(true, false), DrawPixelsWithoutModal);
        else
        {
            runtime.Modal.ModalMessage = null;
            runtime.Modal.ModalTextColor = 0;
            runtime.Modal.ModalIsSpecialItemPopup = false;
        }
    }

    private void RenderSkippedSetupFrame(ClassicFramebuffer screen)
    {
        Span<byte> blackPal = stackalloc byte[ArenaPalette.RawByteCount];
        screen.SetPaletteRgb6(blackPal);
        screen.Clear(0);

        var drawCursor = !runtime.Page.Display.HideCursorDuringHold;

        if (runtime.Page.Display.HasRedrawnMinimalText || !string.IsNullOrEmpty(runtime.Modal.ModalMessage))
        {
            var ctx = BuildRenderContext(drawCursor, false);
            renderer.RenderMinimalLevelUpText(in ctx, runtime.Page.Display.HasRedrawnMinimalText);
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
        var savedSpecial = runtime.Modal.ModalIsSpecialItemPopup;
        runtime.Modal.ModalMessage = null;
        runtime.Modal.ModalTextColor = 0;
        runtime.Modal.ModalIsSpecialItemPopup = false;
        DrawPixels(true, false);
        runtime.Modal.ModalMessage = savedMsg;
        runtime.Modal.ModalTextColor = savedColor;
        runtime.Modal.ModalIsSpecialItemPopup = savedSpecial;
    }

    private void DrawPixelsWithoutModalNoCursor()
    {
        var savedMsg = runtime.Modal.ModalMessage;
        var savedColor = runtime.Modal.ModalTextColor;
        var savedSpecial = runtime.Modal.ModalIsSpecialItemPopup;
        runtime.Modal.ModalMessage = null;
        runtime.Modal.ModalTextColor = 0;
        runtime.Modal.ModalIsSpecialItemPopup = false;
        DrawPixels(false, false);
        runtime.Modal.ModalMessage = savedMsg;
        runtime.Modal.ModalTextColor = savedColor;
        runtime.Modal.ModalIsSpecialItemPopup = savedSpecial;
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
                page.Display.ReturnedFromSpellbook),
            new(levelUp.BonusPoints, levelUp.InLevelUpMode, page.SelectedAttr),
            new(edit.IsEditing, edit.DraftName, edit.CaretPos, edit.CursorBlinkOn),
            new(
                new(runtime.PanelLines.Count > 0 ? runtime.PanelLines : null, modal.PanelFirstLineColor, modal.PanelBodyColor),
                modal.ModalMessage,
                modal.ModalTextColor,
                modal.ModalIsSpecialItemPopup,
                modal.ConfirmPrompt,
                !string.IsNullOrEmpty(modal.ConfirmPrompt) ? YesNoOptions : null,
                page2.ConfirmOpenedCursorPos,
                runtime.QuestLines));
    }
}
