namespace ArenaRE;

/// <summary>Drives the full-screen Character Sheet spellbook viewer (<c>CHARSPEL.IMG</c>) and Page 2 modal pixel dissolves.</summary>
[Level]
public class LevelCharSheetSpellbookController(
    AppMenuHost host,
    WorldSession session,
    WorldSpellmaker spellmaker)
{
    private readonly byte[] transitionPixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] transitionPalRgb6 = new byte[ArenaPalette.RawByteCount];
    private readonly byte[] dissolveFromPixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] dissolveToPixels = new byte[ClassicFramebuffer.PixelCount];
    private CharSheetSpellbookState state = new() { ConfirmRects = [] };

    /// <summary>Gets whether the full-screen <c>CHARSPEL.IMG</c> spellbook viewer is open.</summary>
    public bool IsOpen => state.IsOpen;

    /// <summary>Gets whether inline spell renaming is active on <c>CHARSPEL.IMG</c>.</summary>
    public bool IsRenaming => state.IsOpen && state.Edit.IsRenaming;

    /// <summary>Gets whether a Page 2 modal dissolve is currently active.</summary>
    public bool IsDissolving => host.Dissolve.IsActive;

    /// <summary>Resets all spellbook parchment and dissolve transition state.</summary>
    public void Reset()
    {
        host.Dissolve.Cancel();
        state = new() { ConfirmRects = [] };
    }

    /// <summary>Advances any active pixel dissolve; returns true while dissolving.</summary>
    public bool UpdateDissolve(double delta)
    {
        if (!host.Dissolve.IsActive)
            return false;

        if (host.Dissolve.Update(delta))
        {
            var pending = state.PendingDissolveAction;
            state.PendingDissolveAction = null;
            pending?.Invoke();
        }

        return true;
    }

    /// <summary>Captures before/after frames and dissolves a Page 2 marble message box in.</summary>
    public void StartModalDissolveIn(Action renderBefore, Action applyModalState, Action renderAfterNoCursor)
    {
        if (host.IsModernUiActive)
        {
            applyModalState();
            return;
        }

        renderBefore();
        host.Screen.Pixels.CopyTo(dissolveFromPixels);
        applyModalState();
        renderAfterNoCursor();
        host.Screen.Pixels.CopyTo(dissolveToPixels);
        state.PendingDissolveAction = null;
        host.Dissolve.Start(dissolveFromPixels, dissolveToPixels);
    }

    /// <summary>Captures before/after frames and dissolves a Page 2 marble message box out.</summary>
    public void StartModalDissolveOut(Action renderBefore, Action renderAfterCleanNoCursor, Action onComplete)
    {
        if (host.IsModernUiActive)
        {
            onComplete();
            return;
        }

        renderBefore();
        host.Screen.Pixels.CopyTo(dissolveFromPixels);
        renderAfterCleanNoCursor();
        host.Screen.Pixels.CopyTo(dissolveToPixels);
        state.PendingDissolveAction = onComplete;
        host.Dissolve.Start(dissolveFromPixels, dissolveToPixels);
    }

    /// <summary>Transitions from Page 2 into the full-screen <c>CHARSPEL.IMG</c> viewer for <paramref name="spellIndex"/>.</summary>
    public void OpenSpellPage(CharSheetRuntime runtime, int spellIndex, Action renderCurrentPage2WithCursor)
    {
        if ((uint)spellIndex >= (uint)session.Player.Pack.KnownSpellIds.Count)
            return;

        state.SpellIndex = spellIndex;
        state.DeleteConfirmPrompt = null;
        state.ConfirmRects = [];
        state.Edit = default;
        runtime.Page.ReturnedFromSpellbook = false;

        if (host.IsModernUiActive)
        {
            state.IsOpen = true;
            return;
        }

        var charSpelPal = (host.Assets.TryGetImage("CHARSPEL.IMG") ?? host.Assets.TryGetImage("SPELLMKR.IMG"))?.Palette;
        var sheetPal = host.Assets.TryGetPalette("CHARSHT.COL") ?? host.Assets.WorldPalette;

        if (charSpelPal == null || sheetPal == null)
        {
            state.IsOpen = true;
            return;
        }

        renderCurrentPage2WithCursor();
        host.Screen.Pixels.CopyTo(transitionPixels);
        sheetPal.Rgb6.CopyTo(transitionPalRgb6);
        state.ShowClearedBlack = false;
        state.UseTransitionPixels = true;

        runtime.Fade.StartFullHold(
            ClassicPaletteFade.ReadPaletteLeadRetraces,
            () => runtime.Fade.StartDirectUpload(
                transitionPalRgb6,
                charSpelPal.Rgb6,
                () =>
                {
                    state.UseTransitionPixels = false;
                    state.IsOpen = true;
                }));
    }

    /// <summary>Polls inline rename, Next/Previous Spell, Delete Spell, and Exit controls on <c>CHARSPEL.IMG</c>.</summary>
    public void UpdateSpellPage(CharSheetRuntime runtime, bool clicked, bool rightClicked)
    {
        if (state.Edit.IsRenaming)
        {
            UpdateSpellNameEdit(rightClicked);
            return;
        }

        if (!string.IsNullOrEmpty(state.DeleteConfirmPrompt))
        {
            UpdateDeleteConfirm(runtime, clicked, rightClicked);
            return;
        }

        var cursor = runtime.CursorPos;

        if (clicked && AppMenuHost.ContainsInclusive(CharSheetLayout.SpellPageNameEditRect, cursor))
        {
            BeginSpellNameEdit(cursor.X);
            return;
        }

        if (host.Controls.MenuCancel.WasPressed
            || rightClicked
            || (clicked && cursor.X != 5 && cursor.Y >= CharSheetLayout.SpellPageBarMinY && cursor.X >= CharSheetLayout.SpellPageExitMinX))
        {
            CloseSpellPage(runtime);
            return;
        }

        if (!clicked || cursor.X == 5 || cursor.Y < CharSheetLayout.SpellPageBarMinY)
            return;

        var count = session.Player.Pack.KnownSpellIds.Count;

        if (cursor.X <= CharSheetLayout.SpellPageNextMaxX)
        {
            if (state.SpellIndex + 1 < count)
                SwitchSpellPage(runtime, state.SpellIndex + 1);
        }
        else if (cursor.X is >= CharSheetLayout.SpellPagePrevMinX and <= CharSheetLayout.SpellPagePrevMaxX)
        {
            if (state.SpellIndex > 0)
                SwitchSpellPage(runtime, state.SpellIndex - 1);
        }
        else if (cursor.X is >= CharSheetLayout.SpellPageDeleteMinX and <= CharSheetLayout.SpellPageDeleteMaxX)
        {
            BeginDeletePrompt(runtime);
        }
    }

    private void BeginSpellNameEdit(int clickX)
    {
        var list = session.Player.Pack.KnownSpellIds;

        if ((uint)state.SpellIndex >= (uint)list.Count)
            return;

        var spell = session.State.Archive.TryGetSpell(list[state.SpellIndex]);

        if (spell == null)
            return;

        var edit = state.Edit.NameEdit ?? new ClassicLineEdit(CharSheetLayout.SpellPageMaxNameChars, false, false);
        edit.Reset(spell.Value.Name, CharSheetLayout.SpellPageMaxNameChars, false, false);

        if (host.Ui.ArenaFont is { } font)
            edit.SetCursorFromClickPx(font, Math.Max(0, clickX - CharSheetLayout.SpellPageNameEditRect.Min.X));

        state.Edit.NameEdit = edit;
        state.Edit.IsRenaming = true;
    }

    private void UpdateSpellNameEdit(bool rightClicked)
    {
        var edit = state.Edit.NameEdit;

        if (edit == null)
        {
            state.Edit.IsRenaming = false;
            return;
        }

        var res = rightClicked ? ClassicLineEditResult.Submitted : edit.PollKeyboard(host.Keyboard);

        if (res is ClassicLineEditResult.Submitted or ClassicLineEditResult.Cancelled)
        {
            var list = session.Player.Pack.KnownSpellIds;

            if ((uint)state.SpellIndex < (uint)list.Count)
                session.State.Archive.TryRenameSpell(list[state.SpellIndex], edit.Text);

            state.Edit.IsRenaming = false;
            state.Edit.StaleDisplayedSpell = null;
        }
    }

    private void SwitchSpellPage(CharSheetRuntime runtime, int nextIndex)
    {
        if (host.IsModernUiActive)
        {
            state.Edit.StaleDisplayedSpell = null;
            state.SpellIndex = nextIndex;
            return;
        }

        var charSpelPal = (host.Assets.TryGetImage("CHARSPEL.IMG") ?? host.Assets.TryGetImage("SPELLMKR.IMG"))?.Palette;

        if (charSpelPal == null)
        {
            state.Edit.StaleDisplayedSpell = null;
            state.SpellIndex = nextIndex;
            return;
        }

        DrawSpellPagePixels(host.Screen, runtime.CursorPos, true);
        host.Screen.Pixels.CopyTo(transitionPixels);
        charSpelPal.Rgb6.CopyTo(transitionPalRgb6);
        state.ShowClearedBlack = false;
        state.UseTransitionPixels = true;
        runtime.Fade.StartFullHold(
            ClassicPaletteFade.FastFadeRetraces,
            () =>
            {
                state.UseTransitionPixels = false;
                state.Edit.StaleDisplayedSpell = null;
                state.SpellIndex = nextIndex;
            });
    }

    /// <summary>Renders active dissolves, spell-page transitions, or the <c>CHARSPEL.IMG</c> parchment when active.</summary>
    public bool TryRender(ClassicFramebuffer screen, ClassicPaletteFade fade, Vec2i cursorPos, bool drawCursor)
    {
        if (host.Dissolve.IsActive)
        {
            host.Dissolve.ApplyTo(screen);
            host.Presenter.Present(screen, fade);
            return true;
        }

        if (state.ShowClearedBlack)
        {
            screen.Clear(0);
            host.Presenter.Present(screen, fade);
            return true;
        }

        if (state.UseTransitionPixels)
        {
            transitionPixels.AsSpan().CopyTo(screen.Pixels);
            screen.SetPaletteRgb6(transitionPalRgb6);
            host.Presenter.Present(screen, fade);
            return true;
        }

        if (!state.IsOpen)
            return false;

        DrawSpellPagePixels(screen, cursorPos, drawCursor);
        host.Presenter.Present(screen, fade);
        return true;
    }

    private void BeginDeletePrompt(CharSheetRuntime runtime)
    {
        var list = session.Player.Pack.KnownSpellIds;

        if ((uint)state.SpellIndex >= (uint)list.Count)
            return;

        var spell = state.Edit.StaleDisplayedSpell ?? session.State.Archive.TryGetSpell(list[state.SpellIndex]);
        var spellName = spell?.Name ?? "this spell";
        state.DeleteConfirmPrompt = $"Delete spell\r{spellName}\rfrom your spellbook?";
        state.Edit.DeleteConfirmOpenedCursorPos = runtime.CursorPos;
        state.ConfirmRects = [];
    }

    private void UpdateDeleteConfirm(CharSheetRuntime runtime, bool clicked, bool rightClicked)
    {
        var rects = state.ConfirmRects;
        var effectiveCursor = !host.IsModernUiActive && rects.Length >= 2
            ? ClassicUiBoxHelper.ClampOrWarpMenuCursor(
                runtime.CursorPos, state.Edit.DeleteConfirmOpenedCursorPos, rects[0], rects[^1])
            : runtime.CursorPos;
        var yesClicked = clicked && rects.Length > 0 && AppMenuHost.ContainsInclusive(rects[0], effectiveCursor);
        var noClicked = clicked && rects.Length > 1 && AppMenuHost.ContainsInclusive(rects[1], effectiveCursor);
        var controls = host.Controls;

        if (controls.MenuYes.WasPressed || controls.MenuConfirm.WasPressed || yesClicked)
        {
            StartModalDissolveOut(
                () => DrawSpellPagePixels(host.Screen, runtime.CursorPos, true),
                () => DrawSpellPageWithoutDeletePrompt(host.Screen, runtime.CursorPos),
                () =>
                {
                    state.DeleteConfirmPrompt = null;
                    state.ConfirmRects = [];
                    CommitDeleteSpell(runtime);
                });
            return;
        }

        if (controls.MenuNo.WasPressed || controls.MenuCancel.WasPressed || rightClicked || noClicked)
        {
            StartModalDissolveOut(
                () => DrawSpellPagePixels(host.Screen, runtime.CursorPos, true),
                () => DrawSpellPageWithoutDeletePrompt(host.Screen, runtime.CursorPos),
                () =>
                {
                    state.DeleteConfirmPrompt = null;
                    state.ConfirmRects = [];
                });
        }
    }

    private void DrawSpellPageWithoutDeletePrompt(ClassicFramebuffer screen, Vec2i cursorPos)
    {
        var savedPrompt = state.DeleteConfirmPrompt;
        state.DeleteConfirmPrompt = null;
        DrawSpellPagePixels(screen, cursorPos, false);
        state.DeleteConfirmPrompt = savedPrompt;
    }

    private void CommitDeleteSpell(CharSheetRuntime runtime)
    {
        var list = session.Player.Pack.KnownSpellIds;

        if ((uint)state.SpellIndex >= (uint)list.Count)
        {
            CloseSpellPage(runtime);
            return;
        }

        var oldIndex = state.SpellIndex;
        var deletedSpellId = list[oldIndex];
        var deletedSpell = state.Edit.StaleDisplayedSpell ?? session.State.Archive.TryGetSpell(deletedSpellId);
        list.RemoveAt(oldIndex);

        if (deletedSpellId >= 128)
            session.State.Archive.TryRenameSpell(deletedSpellId, string.Empty);

        if (list.Count == 0)
        {
            state.Edit.StaleDisplayedSpell = null;
            CloseSpellPage(runtime);
            return;
        }

        var nextMark = oldIndex > 0 ? oldIndex - 1 : 0;
        var lastIndex = list.Count - 1;

        if (nextMark == lastIndex)
        {
            state.SpellIndex = nextMark;
            state.Edit.StaleDisplayedSpell = host.IsModernUiActive ? null : deletedSpell;
            return;
        }

        state.SpellIndex = nextMark + 1;
        state.Edit.StaleDisplayedSpell = null;
    }

    private void CloseSpellPage(CharSheetRuntime runtime)
    {
        if (host.IsModernUiActive)
        {
            state.IsOpen = false;
            state.DeleteConfirmPrompt = null;
            state.ConfirmRects = [];
            runtime.Page.Scroll = 0;
            runtime.Page.SelectedRow = 0;
            return;
        }

        DrawSpellPagePixels(host.Screen, runtime.CursorPos, true);
        host.Screen.Pixels.CopyTo(transitionPixels);
        host.Screen.PaletteRgb6.CopyTo(transitionPalRgb6);
        state.ShowClearedBlack = false;
        state.UseTransitionPixels = true;

        var sheetPal = host.Assets.TryGetPalette("CHARSHT.COL") ?? host.Assets.WorldPalette;
        runtime.Fade.StartFadeOut(
            () =>
            {
                state.ShowClearedBlack = true;

                if (sheetPal != null)
                {
                    Span<byte> blackPal = stackalloc byte[ArenaPalette.RawByteCount];
                    runtime.Fade.StartDirectUpload(
                        blackPal,
                        sheetPal.Rgb6,
                        () => CompleteCloseSpellPage(runtime));
                }
                else
                {
                    runtime.Fade.StartBlackHold(
                        ClassicPaletteFade.FastFadeRetraces,
                        () => CompleteCloseSpellPage(runtime));
                }
            },
            ClassicPaletteFade.DefaultFadeOutSteps,
            ClassicPaletteFade.FastFadeRetraces);
    }

    private void CompleteCloseSpellPage(CharSheetRuntime runtime)
    {
        runtime.Fade.Reset();
        state.ShowClearedBlack = false;
        state.UseTransitionPixels = false;
        state.IsOpen = false;
        state.DeleteConfirmPrompt = null;
        state.ConfirmRects = [];
        state.Edit = default;
        runtime.Page.ReturnedFromSpellbook = !host.IsModernUiActive;
        runtime.Page.Scroll = 0;
        runtime.Page.SelectedRow = 0;
    }

    private void DrawSpellPagePixels(ClassicFramebuffer screen, Vec2i cursorPos, bool drawCursor) =>
        state.ConfirmRects = CharSheetSpellbookRenderer.DrawSpellPagePixels(
            host,
            session,
            spellmaker,
            screen,
            in state,
            cursorPos,
            drawCursor);
}
