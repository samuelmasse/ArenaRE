namespace ArenaRE;

/// <summary>Owns pixel dissolve and palette-upload transition buffers and rendering for Character Sheet spellbook and modals.</summary>
[Level]
public class LevelCharSheetTransitions(
    AppMenuHost host,
    WorldSession session,
    WorldSpellmaker spellmaker)
{
    private readonly byte[] transitionPixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] transitionPalRgb6 = new byte[ArenaPalette.RawByteCount];
    private readonly byte[] dissolveFromPixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] dissolveToPixels = new byte[ClassicFramebuffer.PixelCount];

    /// <summary>Gets whether a Page 2 or spellbook modal pixel dissolve is currently active.</summary>
    public bool IsDissolving => host.Dissolve.IsActive;

    /// <summary>Cancels any active pixel dissolve.</summary>
    public void CancelDissolve() => host.Dissolve.Cancel();

    /// <summary>Advances any active pixel dissolve; returns true while dissolving.</summary>
    public bool UpdateDissolve(double delta, ref CharSheetSpellbookState state)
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
    public void StartModalDissolveIn(
        ref CharSheetSpellbookState state, Action renderBefore, Action applyModalState, Action renderAfterNoCursor)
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
    public void StartModalDissolveOut(
        ref CharSheetSpellbookState state, Action renderBefore, Action renderAfterCleanNoCursor, Action onComplete)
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

    /// <summary>Starts the classic Page 2 to <c>CHARSPEL.IMG</c> palette upload hold, returning false if instant.</summary>
    public bool TryStartOpenSpellPageTransition(
        ClassicPaletteFade fade, Action renderCurrentPage2WithCursor, Action onBeginTransition, Action onReady)
    {
        if (host.IsModernUiActive)
            return false;

        var charSpelPal = (host.Assets.TryGetImage("CHARSPEL.IMG") ?? host.Assets.TryGetImage("SPELLMKR.IMG"))?.Palette;
        var sheetPal = host.Assets.TryGetPalette("CHARSHT.COL") ?? host.Assets.WorldPalette;

        if (charSpelPal == null || sheetPal == null)
            return false;

        renderCurrentPage2WithCursor();
        host.Screen.Pixels.CopyTo(transitionPixels);
        sheetPal.Rgb6.CopyTo(transitionPalRgb6);
        onBeginTransition();
        fade.StartFullHold(
            ClassicPaletteFade.ReadPaletteLeadRetraces,
            () => fade.StartDirectUpload(transitionPalRgb6, charSpelPal.Rgb6, onReady));
        return true;
    }

    /// <summary>Starts the classic 3-retrace page-switch hold on <c>CHARSPEL.IMG</c>, returning false if instant.</summary>
    public bool TryStartSwitchSpellPageTransition(
        ClassicPaletteFade fade, ref CharSheetSpellbookState state, Vec2i cursorPos, Action onBeginTransition, Action onComplete)
    {
        if (host.IsModernUiActive)
            return false;

        var charSpelPal = (host.Assets.TryGetImage("CHARSPEL.IMG") ?? host.Assets.TryGetImage("SPELLMKR.IMG"))?.Palette;

        if (charSpelPal == null)
            return false;

        DrawSpellPagePixels(host.Screen, ref state, cursorPos, true);
        host.Screen.Pixels.CopyTo(transitionPixels);
        charSpelPal.Rgb6.CopyTo(transitionPalRgb6);
        onBeginTransition();
        fade.StartFullHold(ClassicPaletteFade.FastFadeRetraces, onComplete);
        return true;
    }

    /// <summary>Starts the classic <c>CHARSPEL.IMG</c> fade-out and <c>CHARSHT.COL</c> upload back to Page 2.</summary>
    public void StartCloseSpellPageTransition(
        ClassicPaletteFade fade,
        ref CharSheetSpellbookState state,
        Vec2i cursorPos,
        Action onBeginTransition,
        Action onShowBlack,
        Action onComplete)
    {
        DrawSpellPagePixels(host.Screen, ref state, cursorPos, true);
        host.Screen.Pixels.CopyTo(transitionPixels);
        host.Screen.PaletteRgb6.CopyTo(transitionPalRgb6);
        onBeginTransition();

        var sheetPal = host.Assets.TryGetPalette("CHARSHT.COL") ?? host.Assets.WorldPalette;
        fade.StartFadeOut(
            () =>
            {
                onShowBlack();

                if (sheetPal != null)
                {
                    Span<byte> blackPal = stackalloc byte[ArenaPalette.RawByteCount];
                    fade.StartDirectUpload(blackPal, sheetPal.Rgb6, onComplete);
                }
                else fade.StartBlackHold(ClassicPaletteFade.FastFadeRetraces, onComplete);
            },
            ClassicPaletteFade.DefaultFadeOutSteps,
            ClassicPaletteFade.FastFadeRetraces);
    }

    /// <summary>Renders active dissolves, spell-page transitions, or the <c>CHARSPEL.IMG</c> parchment when active.</summary>
    public bool TryRender(
        ClassicFramebuffer screen, ClassicPaletteFade fade, ref CharSheetSpellbookState state, Vec2i cursorPos, bool drawCursor)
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

        DrawSpellPagePixels(screen, ref state, cursorPos, drawCursor);
        host.Presenter.Present(screen, fade);
        return true;
    }

    /// <summary>Draws <c>CHARSPEL.IMG</c>, spell metadata, active prompt, and cursor onto <paramref name="screen"/>.</summary>
    public void DrawSpellPagePixels(
        ClassicFramebuffer screen, ref CharSheetSpellbookState state, Vec2i cursorPos, bool drawCursor) =>
        state.ConfirmRects = CharSheetSpellbookRenderer.DrawSpellPagePixels(
            host, session, spellmaker, screen, in state, cursorPos, drawCursor);
}
