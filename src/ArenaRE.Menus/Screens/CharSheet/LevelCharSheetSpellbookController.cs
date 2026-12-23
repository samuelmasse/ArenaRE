namespace ArenaRE;

/// <summary>Drives the full-screen Character Sheet spellbook viewer (<c>CHARSPEL.IMG</c>) and Page 2 modal pixel dissolves.</summary>
[Level]
public class LevelCharSheetSpellbookController(
    AppMenuHost host,
    WorldSession session,
    LevelCharSheetTransitions transitions)
{
    private CharSheetSpellbookState state = new() { ConfirmRects = [] };

    /// <summary>Gets whether the full-screen <c>CHARSPEL.IMG</c> spellbook viewer is open.</summary>
    public bool IsOpen => state.IsOpen;

    /// <summary>Gets whether inline spell renaming is active on <c>CHARSPEL.IMG</c>.</summary>
    public bool IsRenaming => state.IsOpen && state.Edit.IsRenaming;

    /// <summary>Gets whether a Page 2 modal dissolve is currently active.</summary>
    public bool IsDissolving => transitions.IsDissolving;

    /// <summary>Resets all spellbook parchment and dissolve transition state.</summary>
    public void Reset()
    {
        transitions.CancelDissolve();
        state = new() { ConfirmRects = [] };
    }

    /// <summary>Advances any active pixel dissolve; returns true while dissolving.</summary>
    public bool UpdateDissolve(double delta) => transitions.UpdateDissolve(delta, ref state);

    /// <summary>Captures before/after frames and dissolves a Page 2 marble message box in.</summary>
    public void StartModalDissolveIn(Action renderBefore, Action applyModalState, Action renderAfterNoCursor) =>
        transitions.StartModalDissolveIn(ref state, renderBefore, applyModalState, renderAfterNoCursor);

    /// <summary>Captures before/after frames and dissolves a Page 2 marble message box out.</summary>
    public void StartModalDissolveOut(Action renderBefore, Action renderAfterCleanNoCursor, Action onComplete) =>
        transitions.StartModalDissolveOut(ref state, renderBefore, renderAfterCleanNoCursor, onComplete);

    /// <summary>Renders active dissolves, spell-page transitions, or the <c>CHARSPEL.IMG</c> parchment when active.</summary>
    public bool TryRender(ClassicFramebuffer screen, ClassicPaletteFade fade, Vec2i cursorPos, bool drawCursor) =>
        transitions.TryRender(screen, fade, ref state, cursorPos, drawCursor);

    /// <summary>Transitions from Page 2 into the full-screen <c>CHARSPEL.IMG</c> viewer for <paramref name="spellIndex"/>.</summary>
    public void OpenSpellPage(CharSheetRuntime runtime, int spellIndex, Action renderCurrentPage2WithCursor)
    {
        if ((uint)spellIndex >= (uint)session.Player.Pack.KnownSpellIds.Count)
            return;

        state.SpellIndex = spellIndex;
        state.DeleteConfirmPrompt = null;
        state.ConfirmRects = [];
        state.Edit = default;
        runtime.Page.Display.ReturnedFromSpellbook = false;

        var started = transitions.TryStartOpenSpellPageTransition(
            runtime.Fade,
            renderCurrentPage2WithCursor,
            () =>
            {
                state.ShowClearedBlack = false;
                state.UseTransitionPixels = true;
            },
            () =>
            {
                state.UseTransitionPixels = false;
                state.IsOpen = true;
            });

        if (!started)
            state.IsOpen = true;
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

        var exitClicked = clicked
            && cursor.X != 5
            && cursor.Y >= CharSheetLayout.SpellPageBarMinY
            && cursor.X >= CharSheetLayout.SpellPageExitMinX;

        if (host.Controls.MenuCancel.WasPressed || rightClicked || exitClicked)
        {
            CloseSpellPage(runtime);
            return;
        }

        if (!clicked || cursor.X == 5 || cursor.Y < CharSheetLayout.SpellPageBarMinY)
            return;

        HandleBottomBarClick(runtime, cursor.X);
    }

    private void HandleBottomBarClick(CharSheetRuntime runtime, int cursorX)
    {
        var count = session.Player.Pack.KnownSpellIds.Count;

        if (cursorX <= CharSheetLayout.SpellPageNextMaxX)
        {
            if (state.SpellIndex + 1 < count)
                SwitchSpellPage(runtime, state.SpellIndex + 1);
        }
        else if (cursorX is >= CharSheetLayout.SpellPagePrevMinX and <= CharSheetLayout.SpellPagePrevMaxX)
        {
            if (state.SpellIndex > 0)
                SwitchSpellPage(runtime, state.SpellIndex - 1);
        }
        else if (cursorX is >= CharSheetLayout.SpellPageDeleteMinX and <= CharSheetLayout.SpellPageDeleteMaxX)
            BeginDeletePrompt(runtime);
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
        var started = transitions.TryStartSwitchSpellPageTransition(
            runtime.Fade,
            ref state,
            runtime.CursorPos,
            () =>
            {
                state.ShowClearedBlack = false;
                state.UseTransitionPixels = true;
            },
            () =>
            {
                state.UseTransitionPixels = false;
                state.Edit.StaleDisplayedSpell = null;
                state.SpellIndex = nextIndex;
            });

        if (!started)
        {
            state.Edit.StaleDisplayedSpell = null;
            state.SpellIndex = nextIndex;
        }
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
                () => transitions.DrawSpellPagePixels(host.Screen, ref state, runtime.CursorPos, true),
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
                () => transitions.DrawSpellPagePixels(host.Screen, ref state, runtime.CursorPos, true),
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
        transitions.DrawSpellPagePixels(screen, ref state, cursorPos, false);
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

        if (nextMark == list.Count - 1)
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

        transitions.StartCloseSpellPageTransition(
            runtime.Fade,
            ref state,
            runtime.CursorPos,
            () =>
            {
                state.ShowClearedBlack = false;
                state.UseTransitionPixels = true;
            },
            () => state.ShowClearedBlack = true,
            () => CompleteCloseSpellPage(runtime));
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
        runtime.Page.Display.ReturnedFromSpellbook = !host.IsModernUiActive;
        runtime.Page.Scroll = 0;
        runtime.Page.SelectedRow = 0;
    }
}
