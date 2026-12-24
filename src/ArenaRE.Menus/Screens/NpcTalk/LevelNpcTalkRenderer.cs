namespace ArenaRE;

/// <summary>Renders NPC dialogue stacked menus, scrollable <c>Where is...</c> pickers, text replies, and dissolves.</summary>
[Level]
public class LevelNpcTalkRenderer(
    AppArenaContent content,
    AppMenuHost host,
    AppScreenHandoffState handoff,
    LevelClassic3DRenderer renderer3D,
    LevelNpcDialogueService dialogue,
    LevelNpcTalkRuntime runtime,
    LevelModernRenderer? modernRenderer)
{
    private const byte DefaultTalkTextColor = 0x60;
    private bool showPostDissolveCleanBackdrop;

    private NpcTalkScreenBuffers buffers = new()
    {
        Backdrop = new byte[ClassicFramebuffer.PixelCount],
        DissolveFrom = new byte[ClassicFramebuffer.PixelCount],
        DissolveTo = new byte[ClassicFramebuffer.PixelCount],
    };

    private NpcTalkMenus Menus => content.Catalog.Tables.Domains.UiScreens.NpcTalk.Menus;

    /// <summary>Captures the frozen 3D + HUD framebuffer as the clean dialogue backdrop and cancels any active dissolve.</summary>
    public void CaptureBackdrop()
    {
        host.Screen.Pixels.CopyTo(buffers.Backdrop);
        buffers.HasBackdrop = true;
        host.Dissolve.Cancel();
        runtime.PendingAfterDissolve = null;
        showPostDissolveCleanBackdrop = false;
    }

    /// <summary>Advances the active pixel dissolve and invokes any completion callback; returns true while dissolving.</summary>
    public bool StepDissolve(double delta)
    {
        showPostDissolveCleanBackdrop = false;

        if (!host.Dissolve.IsActive)
            return false;

        if (host.Dissolve.Update(delta))
        {
            var next = runtime.PendingAfterDissolve;
            runtime.PendingAfterDissolve = null;
            next?.Invoke();

            if (next != null
                && !host.IsModernUiActive
                && !host.Dissolve.IsActive
                && runtime.Menu.Mode == NpcTalkMenuMode.RumorsMenu)
            {
                showPostDissolveCleanBackdrop = true;
            }
        }

        return true;
    }

    /// <summary>Renders and presents either the in-flight pixel dissolve or the live dialogue menu/reply screen.</summary>
    public void RenderFrame()
    {
        var useModern = host.RenderSettings.IsModern && modernRenderer is { CanRender: true };

        if (useModern && host.Overlay.IsModernUiOwningScreen)
        {
            modernRenderer!.RenderModernUiScene(
                host.Screen.PaletteRgba8,
                renderer3D.DetailRings,
                0f,
                blankViewport: false,
                drawLiveOverlays: true,
                drawWeapon: modernRenderer.IsWeaponDrawn);
            return;
        }

        if (host.Dissolve.IsActive)
        {
            host.Dissolve.ApplyTo(host.Screen);

            if (useModern)
                PresentModernSubscreen(drawCursor: false, isDissolving: true);
            else host.Presenter.Present(host.Screen);

            return;
        }

        if (showPostDissolveCleanBackdrop)
        {
            if (buffers.HasBackdrop)
                buffers.Backdrop.AsSpan().CopyTo(host.Screen.Pixels);

            if (useModern)
                PresentModernSubscreen(drawCursor: false, isDissolving: false);
            else host.Presenter.Present(host.Screen);

            return;
        }

        var drawCursor = RenderCurrentModeToFramebuffer(useModern ? false : null);

        if (useModern)
            PresentModernSubscreen(drawCursor, isDissolving: false);
        else host.Presenter.Present(host.Screen);
    }

    /// <summary>Dissolves the current dialogue UI out to the frozen 3D backdrop, then invokes <paramref name="onComplete"/>.</summary>
    public void StartDissolveOutToBackdrop(Action onComplete, bool keepCursor)
    {
        handoff.PendingNpcTalkDissolveFromPixels = null;

        if (host.IsModernUiActive)
        {
            host.Dissolve.Cancel();
            runtime.PendingAfterDissolve = null;
            onComplete();
            return;
        }

        RenderCurrentModeToFramebuffer(keepCursor);
        host.Screen.Pixels.CopyTo(buffers.DissolveFrom);
        buffers.Backdrop.AsSpan().CopyTo(buffers.DissolveTo);
        runtime.PendingAfterDissolve = onComplete;
        host.Dissolve.Start(buffers.DissolveFrom, buffers.DissolveTo);
        host.Dissolve.ApplyTo(host.Screen);
    }

    /// <summary>Dissolves a centered marble text reply box onto screen from the backdrop or current menu screen.</summary>
    public void ShowTextReply(string text, bool closeAfterReply, bool dissolveFromCurrentScreen)
    {
        if (host.IsModernUiActive)
        {
            runtime.Menu.DialogueText = text;
            runtime.Menu.CloseAfterReply = closeAfterReply;
            runtime.Menu.Mode = NpcTalkMenuMode.TextReply;
            runtime.PendingAfterDissolve = null;
            host.Dissolve.Cancel();
            return;
        }

        if (dissolveFromCurrentScreen)
        {
            handoff.PendingNpcTalkDissolveFromPixels = null;
            RenderCurrentModeToFramebuffer(true);
            host.Screen.Pixels.CopyTo(buffers.DissolveFrom);
        }
        else if (handoff.PendingNpcTalkDissolveFromPixels is { } preSaved
            && preSaved.Length == buffers.DissolveFrom.Length)
        {
            preSaved.AsSpan().CopyTo(buffers.DissolveFrom);
            handoff.PendingNpcTalkDissolveFromPixels = null;
        }
        else buffers.Backdrop.AsSpan().CopyTo(buffers.DissolveFrom);

        runtime.Menu.DialogueText = text;
        runtime.Menu.CloseAfterReply = closeAfterReply;
        runtime.Menu.Mode = NpcTalkMenuMode.TextReply;
        RenderCurrentModeToFramebuffer(false);
        host.Screen.Pixels.CopyTo(buffers.DissolveTo);
        runtime.PendingAfterDissolve = null;
        host.Dissolve.Start(buffers.DissolveFrom, buffers.DissolveTo);
        host.Dissolve.ApplyTo(host.Screen);
    }

    /// <summary>Returns the unpacked <c>ASK ABOUT ?</c> stacked menu title.</summary>
    public string GetMainMenuTitle() => Menus.TalkMenuTitle;

    /// <summary>Returns the unpacked <c>Rumor Type</c> stacked menu title.</summary>
    public string GetRumorMenuTitle() => Menus.RumorMenuTitle;

    /// <summary>Returns the unpacked 4-item <c>ASK ABOUT ?</c> stacked menu labels.</summary>
    public string[] GetMainMenuOptions() => Menus.TalkMenuEntries;

    /// <summary>Returns the unpacked 2-item <c>Rumor Type</c> stacked menu labels.</summary>
    public string[] GetRumorMenuOptions() => Menus.RumorMenuEntries;

    private void PresentModernSubscreen(bool drawCursor, bool isDissolving)
    {
        var input = new ModernSubscreenOverlayInput(
            host.Screen,
            ResolveCursorDrawPos(),
            LevelClassicHudRenderer.HudTopY,
            drawCursor,
            HasForegroundDiff: true,
            IsDissolving: isDissolving,
            BlankViewport: false,
            DissolveFromBlack: isDissolving && host.Dissolve.IsSourceViewportBlanked);
        modernRenderer!.RenderSubscreenFrame(
            in input,
            buffers.Backdrop,
            buffers.DissolveFrom,
            buffers.DissolveTo,
            host.Dissolve.RevealMask,
            host.Screen.PaletteRgba8,
            renderer3D.DetailRings);
    }

    private bool RenderCurrentModeToFramebuffer(bool? drawCursorOverride)
    {
        if (buffers.HasBackdrop)
            buffers.Backdrop.AsSpan().CopyTo(host.Screen.Pixels);
        else
        {
            if (host.Assets.WorldPalette != null)
                host.Screen.SetPalette(host.Assets.WorldPalette);

            renderer3D.RenderWorld(host.Screen);
        }

        var drawCursor = RenderActiveModeOverlay();

        if (drawCursorOverride ?? drawCursor)
            host.Ui.DrawCursor(host.Screen, ResolveCursorDrawPos());

        return drawCursor;
    }

    private Vec2i ResolveCursorDrawPos()
    {
        var isStackedMenu = runtime.Menu.Mode is NpcTalkMenuMode.MainMenu or NpcTalkMenuMode.RumorsMenu;

        if (!host.IsModernUiActive && isStackedMenu && runtime.Hits.LastMenuRects.Length > 0)
        {
            return ClassicUiBoxHelper.ClampOrWarpMenuCursor(
                runtime.Menu.CursorPos,
                runtime.Menu.OpenedCursorPos,
                runtime.Hits.LastMenuRects[0],
                runtime.Hits.LastMenuRects[^1]);
        }

        return runtime.Menu.CursorPos;
    }

    private bool RenderActiveModeOverlay()
    {
        switch (runtime.Menu.Mode)
        {
            case NpcTalkMenuMode.MainMenu:
                runtime.Hits.LastMenuRects = DrawStackedTalkMenu(Menus.TalkMenuTitle, Menus.TalkMenuEntries);
                return true;
            case NpcTalkMenuMode.WhereIsCategory:
                runtime.Hits.LastListLayout = host.Ui.DrawListWindow(
                    host.Screen, ArenaListKind.NpcWhereIs, null,
                    dialogue.GetWhereIsCategoryLabels(in runtime.Flags),
                    runtime.Menu.ListScroll, runtime.Menu.ListSelected, runtime.Menu.CursorPos);
                return true;
            case NpcTalkMenuMode.WhereIsSpecific:
                runtime.Hits.LastListLayout = host.Ui.DrawListWindow(
                    host.Screen, ArenaListKind.NpcWhereIs, null,
                    runtime.SpecificList.Labels,
                    runtime.Menu.ListScroll, runtime.Menu.ListSelected, runtime.Menu.CursorPos);
                return true;
            case NpcTalkMenuMode.RumorsMenu:
                runtime.Hits.LastMenuRects = DrawStackedTalkMenu(Menus.RumorMenuTitle, Menus.RumorMenuEntries);
                return true;
            case NpcTalkMenuMode.TextReply:
                RenderTextReplyBox();
                return false;
            default:
                return true;
        }
    }

    private Box2i[] DrawStackedTalkMenu(string title, IReadOnlyList<string> entries) => host.Ui.DrawStackedMenu(
        host.Screen, host.Ui.MarbleTiles, host.Ui.FontA, title, entries, runtime.Menu.CursorPos, 0x60, 0xC0, 5, ClassicFramebuffer.Height);

    private void RenderTextReplyBox()
    {
        var text = runtime.Menu.DialogueText;

        if (string.IsNullOrEmpty(text))
            return;

        var wrapped = TextFormattingRules.WrapDosText(text, 60);
        var clipBottom = handoff.UseFullScreenNpcTalkReply
            ? ClassicFramebuffer.Height
            : LevelClassicHudRenderer.HudTopY;
        host.Ui.DrawMessageBox(
            host.Screen,
            host.Ui.MarbleTiles,
            host.Ui.ArenaFont,
            wrapped,
            DefaultTalkTextColor,
            5,
            true,
            true,
            0,
            0,
            0,
            clipBottom,
            true);
    }
}
