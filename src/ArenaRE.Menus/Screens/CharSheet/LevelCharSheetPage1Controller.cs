namespace ArenaRE;

/// <summary>Handles Character Sheet Page 1 stats, inline rename, level-up bonus allocation, and exit transitions.</summary>
[Level]
public class LevelCharSheetPage1Controller(
    AppMenuHost host,
    AppScreenHandoffState handoff,
    AppWorldLifecycle lifecycle,
    WorldSession session,
    WorldLevelUpAllocator levelUp,
    LevelCharSheetPage2Controller page2)
{
    private const double AttrArrowDelayRetraces = 20.0;

    /// <summary>Applies pending Oghma Infinium entry RNG rolls and initial bonus-point allocation on state load.</summary>
    public void InitializeLoadBonus(CharSheetRuntime runtime, int pendingInitial)
    {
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
            StartLevelUpAllocation(runtime, pendingInitial);
    }

    /// <summary>Begins or tops up bonus attribute allocation and focuses Page 1.</summary>
    public void StartLevelUpAllocation(CharSheetRuntime runtime, int bonusPoints)
    {
        if (!levelUp.BeginOrAdd(bonusPoints))
            return;

        runtime.Page.Page = 0;
        runtime.Page.SelectedAttr = 0;
        runtime.Modal.ModalMessage = null;
        runtime.Modal.ConfirmPrompt = null;
        runtime.PanelLines.Clear();
    }

    /// <summary>Processes Page 1 clicks, rename, close, next-page switch, and level-up bonus controls.</summary>
    public void UpdatePage1(CharSheetRuntime runtime, bool clicked, bool rightClicked, bool mainHeld)
    {
        if (runtime.NameEdit.IsEditing)
        {
            UpdateNameInlineEdit(runtime, clicked, rightClicked);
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
            TryCloseCharSheet(runtime);
            return;
        }

        var nextPressed = host.Keyboard.IsKeyPressed(Keys.N)
            || (!levelUp.InLevelUpMode && clicked && AppMenuHost.ContainsInclusive(CharSheetLayout.P1NextPageRect, runtime.CursorPos));

        if (nextPressed)
        {
            if (levelUp.InLevelUpMode)
            {
                if (!VerifyAllBonusPointsSpent(runtime))
                    return;

                levelUp.FinalizeAllocation(false);
            }

            page2.EnterPage2(runtime);
            return;
        }

        if (levelUp.InLevelUpMode)
            UpdateLevelUpControls(runtime, clicked, mainHeld);
    }

    /// <summary>Advances the classic delayed attribute-arrow click timer; returns true while waiting.</summary>
    public bool StepPendingAttrClick(CharSheetRuntime runtime, double delta)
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

            if (levelUp.BonusPoints != prevBonus && runtime.Page.Display.SkipInitialSheetDraw)
                runtime.Page.Display.HasRedrawnMinimalText = true;
        }

        return true;
    }

    /// <summary>Processes inline keyboard editing for the character's name on Page 1.</summary>
    public void UpdateNameInlineEdit(CharSheetRuntime runtime, bool clicked, bool rightClicked)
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

    /// <summary>Validates that all level-up bonus points are spent and closes the Character Sheet cleanly.</summary>
    public void TryCloseCharSheet(CharSheetRuntime runtime)
    {
        if (!VerifyAllBonusPointsSpent(runtime))
            return;

        if (host.IsModernUiActive || host.Overlay.IsModernUiOwningScreen)
        {
            CloseFromModernUi();
            return;
        }

        if (levelUp.InLevelUpMode)
        {
            CloseFromClassicLevelUp(runtime);
            return;
        }

        CloseFromClassicSheet(runtime);
    }

    private void UpdateLevelUpControls(CharSheetRuntime runtime, bool clicked, bool mainHeld)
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

        if (clicked || (!host.IsModernUiActive && mainHeld))
            HandleLevelUpArrowClick(runtime);
    }

    private void HandleLevelUpArrowClick(CharSheetRuntime runtime)
    {
        ref var page = ref runtime.Page;

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
        {
            if (AppMenuHost.ContainsInclusive(CharSheetLayout.GetAttrSelectRect(i), runtime.CursorPos))
            {
                page.SelectedAttr = i;
                break;
            }
        }

        if (AppMenuHost.ContainsInclusive(CharSheetLayout.GetUpArrowRect(page.SelectedAttr), runtime.CursorPos))
            ApplyLevelUpArrowDelta(runtime, 1);
        else if (AppMenuHost.ContainsInclusive(CharSheetLayout.GetDownArrowRect(page.SelectedAttr), runtime.CursorPos))
            ApplyLevelUpArrowDelta(runtime, -1);
    }

    private void ApplyLevelUpArrowDelta(CharSheetRuntime runtime, int delta)
    {
        if (host.IsModernUiActive)
        {
            if (delta > 0)
                levelUp.TrySpendPoint(runtime.Page.SelectedAttr);
            else levelUp.TryUndoPoint(runtime.Page.SelectedAttr);
            return;
        }

        runtime.AttrDelay.PendingDelta = delta;
        runtime.AttrDelay.PendingTimer = AttrArrowDelayRetraces / ClassicPaletteFade.VgaRetraceHz;
    }

    private bool VerifyAllBonusPointsSpent(CharSheetRuntime runtime)
    {
        if (levelUp.VerifyAllPointsSpent(out var notice))
            return true;

        runtime.Modal.ModalMessage = notice;
        return false;
    }

    private void CloseFromModernUi()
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
    }

    private void CloseFromClassicLevelUp(CharSheetRuntime runtime)
    {
        session.State.Flags.CharSheetPointsOffered = true;

        if (runtime.Page.Display.SkipInitialSheetDraw)
            runtime.Page.Display.HideCursorDuringHold = true;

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
    }

    private void CloseFromClassicSheet(CharSheetRuntime runtime)
    {
        levelUp.FinalizeAllocation(false);
        handoff.PreserveHudPortraitOnNextResume = true;
        handoff.SkipHudBarsOnNextResume = true;
        runtime.Fade.StartFadeOut(() =>
        {
            runtime.Page.Display.ShowClearedBlack = true;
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
