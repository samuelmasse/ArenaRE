namespace ArenaRE;

/// <summary>Manages blocking gameplay marble message boxes, instant town notices, and modal pixel dissolves.</summary>
[Level]
public class LevelPlayMessageBoxController(
    AppMenuHost menuHost,
    LevelPlayRenderHub render,
    LevelPlayModalRenderer modalRenderer,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper)
{
    /// <summary>Dismisses the active message box immediately and runs any dismiss callback for Modern UI.</summary>
    public void ModernDismiss()
    {
        menuHost.Dissolve.Cancel();
        var active = runtime.Modal.ModalCursor.ActiveMessageBox;
        runtime.Modal.ModalCursor.ActiveMessageBox = null;
        runtime.Core.Selection.Modal = ActivePlayModal.None;
        active?.OnDismiss?.Invoke();
    }

    /// <summary>Opens a blocking marble message box with classic pixel dissolve IN (or instant presentation).</summary>
    public void OpenMessageBox(string text, in PlayMessageBoxOptions options)
    {
        if (string.IsNullOrEmpty(text))
        {
            options.OnDismiss?.Invoke();
            return;
        }

        ref var df = ref runtime.Modal.DissolveFlags;
        renderHelper.Session.State.Flags.PendingUnconsumedKeyInBuffer = false;
        df.ModalSavedCursorRegion = render.Input.ActiveCursorRegion;
        var usePreSavedVram = df.ModalHasPreSavedVram;
        df.ModalHasPreSavedVram = false;
        render.Input.ResetTransientState();

        var framebuffer = menuHost.Screen;
        var bufs = runtime.Buffers;
        var mb = runtime.ModalBuffers;
        framebuffer.Pixels.CopyTo(bufs.ModalBackdropPixels);
        DrawMessageBoxIntoFramebuffer(framebuffer, text, in options);
        framebuffer.Pixels.CopyTo(mb.ModalBoxPixels);

        runtime.Modal.ModalCursor.ActiveMessageBox = new(
            text, options.TextColor, options.ClipBottom, options.Margin, options.OnDismiss, options.Instant);
        runtime.Core.Selection.Modal = ActivePlayModal.MessageBox;
        df.ModalDissolvingOut = false;
        runtime.Core.CursorSave.AwaitingModalMouseRelease = menuHost.Mouse.IsMainDown() || menuHost.Mouse.IsSecondaryDown();

        var skipDissolve = options.Instant
            || menuHost.IsModernUiActive
            || (renderHelper.Session.State.Flags.PendingFlags & 0x0002) != 0;

        if (skipDissolve)
        {
            menuHost.Dissolve.Cancel();
            mb.ModalBoxPixels.AsSpan().CopyTo(framebuffer.Pixels);
            return;
        }

        menuHost.Dissolve.Start(usePreSavedVram ? bufs.ModalDissolveFromPixels : bufs.ModalBackdropPixels, mb.ModalBoxPixels);
    }

    private void DrawMessageBoxIntoFramebuffer(ClassicFramebuffer framebuffer, string text, in PlayMessageBoxOptions options)
    {
        var ui = menuHost.Ui;

        if (!string.IsNullOrEmpty(options.TopBannerText) && ui.FontA != null)
            framebuffer.DrawTextCentered(ui.FontA, options.TopBannerText, ClassicFramebuffer.Width / 2, 20, 0x3E);

        ui.DrawMessageBox(
            framebuffer, ui.MarbleTiles, ResolveFont(options.Font), text, options.TextColor, options.Margin,
            true, true, 0, 0, 0, options.ClipBottom, options.LeftAlignLines);
    }

    /// <summary>Dissolves the currently rendered camp or main-quest stacked menu out to the clean 3D backdrop.</summary>
    public void DissolveCampMenuOut(Action? afterDissolve)
    {
        if (menuHost.IsModernUiActive || (renderHelper.Session.State.Flags.PendingFlags & 0x0002) != 0)
        {
            menuHost.Dissolve.Cancel();
            runtime.Modal.DissolveFlags.ModalDissolvingOut = false;
            runtime.Modal.DissolveFlags.PendingModalDissolveAction = null;
            runtime.Core.Selection.Modal = ActivePlayModal.None;
            afterDissolve?.Invoke();
            return;
        }

        var framebuffer = menuHost.Screen;
        var bufs = runtime.Buffers;
        var mb = runtime.ModalBuffers;

        if (runtime.Core.CursorFrame.HasRenderedWorldFrame)
            bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);

        var ctx = renderHelper.BuildModalRenderContext(drawCursor: true);
        var edit = new PlayModalEditContext(
            runtime.Modal.ModalCursor.ActiveRiddle, null, null, null,
            runtime.Modal.ModalCursor.ModalOpenCursorPos, runtime.Modal.PalaceQuestState.IsPromptActive);
        modalRenderer.Render(in ctx, in edit);
        framebuffer.Pixels.CopyTo(mb.ModalBoxPixels);

        if (runtime.Core.CursorFrame.HasRenderedWorldFrame)
            bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(bufs.ModalBackdropPixels);
        else framebuffer.Pixels.CopyTo(bufs.ModalBackdropPixels);

        ref var df = ref runtime.Modal.DissolveFlags;
        df.PendingModalDissolveAction = afterDissolve;
        df.ModalHasPreSavedVram = false;
        df.ModalDrawHudOnDismiss = false;
        df.ModalPresentShakenOnDismiss = afterDissolve == null;
        df.ModalSavedCursorRegion = -1;
        df.ModalDissolvingOut = true;
        runtime.Core.CursorSave.AwaitingModalMouseRelease = menuHost.Mouse.IsMainDown() || menuHost.Mouse.IsSecondaryDown();
        menuHost.Dissolve.Start(mb.ModalBoxPixels, bufs.ModalBackdropPixels);
    }

    /// <summary>Steps or skips an active modal pixel dissolve IN or OUT animation.</summary>
    public void UpdateModalDissolve(double delta)
    {
        var mouse = menuHost.Mouse;
        var controls = menuHost.Controls;
        ref var cs = ref runtime.Core.CursorSave;

        if (cs.AwaitingModalMouseRelease && !mouse.IsMainDown() && !mouse.IsSecondaryDown())
            cs.AwaitingModalMouseRelease = false;

        var canKey = !menuHost.IsOverlayCapturingInput;
        var mouseSkip = menuHost.CanAcceptRawClick
            && !cs.AwaitingModalMouseRelease
            && (mouse.IsMainPressed() || mouse.IsSecondaryPressed());
        var skipPressed = mouseSkip
            || (canKey && (controls.MenuAdvance.WasPressed || controls.MenuConfirm.WasPressed || controls.MenuCancel.WasPressed));

        bool done;

        if (skipPressed)
        {
            menuHost.Dissolve.Finish(menuHost.Screen);
            done = true;
        }
        else done = menuHost.Dissolve.Update(delta);

        if (!done)
            return;

        if (runtime.Modal.DissolveFlags.ModalDissolvingOut)
        {
            CompleteDissolveOut();
            return;
        }

        runtime.ModalBuffers.ModalBoxPixels.AsSpan().CopyTo(menuHost.Screen.Pixels);
        cs.AwaitingModalMouseRelease = mouse.IsMainDown() || mouse.IsSecondaryDown();
    }

    /// <summary>Polls dismissal input while <see cref="ActivePlayModal.MessageBox"/> is open.</summary>
    public void UpdateMessageBoxInput()
    {
        var controls = menuHost.Controls;
        var mouse = menuHost.Mouse;
        ref var cs = ref runtime.Core.CursorSave;

        var mouseDismiss = menuHost.CanAcceptRawClick
            && !cs.AwaitingModalMouseRelease
            && (mouse.IsMainPressed() || mouse.IsSecondaryPressed());

        var anyKeyDismiss = HasAnyNonModifierKeyPressed(menuHost.Keyboard);
        var keyDismiss = anyKeyDismiss
            || controls.MenuCancel.WasPressed
            || controls.MenuAdvance.WasPressed
            || controls.MenuConfirm.WasPressed;

        if (!keyDismiss && !mouseDismiss)
            return;

        renderHelper.Session.State.Flags.PendingUnconsumedKeyInBuffer = keyDismiss && !mouseDismiss;

        ref var mc = ref runtime.Modal.ModalCursor;
        var mb = runtime.ModalBuffers;

        if (mc.ActiveMessageBox is { Instant: true }
            || (renderHelper.Session.State.Flags.PendingFlags & 0x0002) != 0)
        {
            DismissInstantMessageBox();
            return;
        }

        runtime.Modal.DissolveFlags.ModalDissolvingOut = true;
        cs.AwaitingModalMouseRelease = mouse.IsMainDown() || mouse.IsSecondaryDown();
        menuHost.Dissolve.Start(mb.ModalBoxPixels, runtime.Buffers.ModalBackdropPixels);
    }

    private static bool HasAnyNonModifierKeyPressed(RootKeyboard keyboard)
    {
        var pressed = keyboard.PressedKeys;

        for (var i = 0; i < pressed.Length; i++)
        {
            if (pressed[i] is not (Keys.LeftShift or Keys.RightShift
                or Keys.LeftControl or Keys.RightControl
                or Keys.LeftAlt or Keys.RightAlt
                or Keys.LeftSuper or Keys.RightSuper
                or Keys.CapsLock or Keys.NumLock or Keys.ScrollLock or Keys.Menu))
            {
                return true;
            }
        }

        return false;
    }

    private void CompleteDissolveOut()
    {
        var framebuffer = menuHost.Screen;
        var bufs = runtime.Buffers;
        ref var df = ref runtime.Modal.DissolveFlags;
        ref var mc = ref runtime.Modal.ModalCursor;

        df.ModalDissolvingOut = false;
        bufs.ModalBackdropPixels.AsSpan().CopyTo(framebuffer.Pixels);
        bufs.ModalBackdropPixels.AsSpan().CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;

        var onDismiss = df.PendingModalDissolveAction ?? mc.ActiveMessageBox?.OnDismiss;
        df.PendingModalDissolveAction = null;
        var drawHud = df.ModalDrawHudOnDismiss;
        var suppressCursor = df.ModalSuppressCursorOnDismiss;
        var presentShaken = df.ModalPresentShakenOnDismiss;
        var savedRegion = df.ModalSavedCursorRegion;
        df.ModalDrawHudOnDismiss = false;
        df.ModalSuppressCursorOnDismiss = false;
        df.ModalPresentShakenOnDismiss = false;
        df.ModalSavedCursorRegion = -1;
        mc.ActiveMessageBox = null;
        runtime.Core.Selection.Modal = ActivePlayModal.None;
        runtime.Core.Timing.FrameAccumulatorSeconds = 0.0;
        runtime.Core.CursorSave.AwaitingModalMouseRelease = menuHost.Mouse.IsMainDown() || menuHost.Mouse.IsSecondaryDown();

        var preservedShakenRow146 = presentShaken && RestoreShakenAfterDismiss(framebuffer, bufs, savedRegion);

        if (drawHud)
            RedrawHudAfterDissolveOut(framebuffer, bufs, savedRegion, preservedShakenRow146);

        if (suppressCursor)
            runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;

        render.Input.ResetTransientState();

        if (savedRegion >= 0)
            render.Input.RestoreCursorRegion(savedRegion);

        onDismiss?.Invoke();
    }

    private void RedrawHudAfterDissolveOut(
        ClassicFramebuffer framebuffer, LevelPlayBuffers bufs, int savedRegion, bool preserveShakenRow146)
    {
        var backdropBlank = !menuHost.IsModernUiActive
            && bufs.ModalBackdropPixels.AsSpan(0, LevelClassicHudRenderer.HudTopY * ClassicFramebuffer.Width)
                .IndexOfAnyExcept((byte)0) < 0;
        var viewShake = !backdropBlank && !preserveShakenRow146 ? renderHelper.ResolvePresentViewShake() : 0;
        var target = viewShake != 0 ? bufs.DrawPage : framebuffer;
        renderHelper.RenderHudOverlaysPreservingWeapon(
            target, render.Input.CursorPosition, true, savedRegion, HudRenderOptions.OverlaysOnly);
        if (!preserveShakenRow146) LevelPlayWorldLookup.ClearRow146(target);
        if (viewShake != 0) LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, viewShake);
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        if (backdropBlank) runtime.Core.ModernHold.HoldBlankViewportWithOverlaysUntilNextTick = true;
    }

    private bool RestoreShakenAfterDismiss(ClassicFramebuffer framebuffer, LevelPlayBuffers bufs, int savedRegion)
    {
        render.HudRenderer.DrawEffectMessage(bufs.DrawPage, null);
        render.HudRenderer.DrawEffectMessage(framebuffer, null);
        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);
        var deferredShake = renderHelper.ResolvePresentViewShake();

        if (deferredShake == 0)
        {
            LevelPlayWorldLookup.ClearRow146(framebuffer);
            framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
            return false;
        }

        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, deferredShake);
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);

        if (render.Input.CursorPosition.Y >= LevelClassicHudRenderer.HudTopY)
            return true;

        var cursorRegion = savedRegion >= 0 ? savedRegion : render.Input.ActiveCursorRegion;
        render.HudRenderer.DrawCursorOverlay(bufs.DrawPage, render.Input.CursorPosition, cursorRegion);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, deferredShake);
        framebuffer.Pixels.CopyTo(bufs.WorldHudShakenCursorPixels);

        ref var cf = ref runtime.Core.CursorFrame;
        cf.HasShakenViewportCursorFrame = true;
        cf.LastShakenCursorPos = render.Input.CursorPosition;
        cf.LastShakenCursorRegion = cursorRegion;
        return true;
    }

    private void DismissInstantMessageBox()
    {
        var framebuffer = menuHost.Screen;
        var bufs = runtime.Buffers;
        var mb = runtime.ModalBuffers;
        ref var df = ref runtime.Modal.DissolveFlags;
        ref var mc = ref runtime.Modal.ModalCursor;

        mb.ModalBoxPixels.AsSpan().CopyTo(framebuffer.Pixels);
        mb.ModalBoxPixels.AsSpan().CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.ModernHold.HoldModalOverlayUntilNextTick = true;

        var onDismiss = mc.ActiveMessageBox?.OnDismiss;
        var savedRegion = df.ModalSavedCursorRegion;
        df.ModalDrawHudOnDismiss = false;
        df.ModalSuppressCursorOnDismiss = false;
        df.ModalSavedCursorRegion = -1;
        mc.ActiveMessageBox = null;
        runtime.Core.Selection.Modal = ActivePlayModal.None;
        runtime.Core.Timing.FrameAccumulatorSeconds = 0.0;
        runtime.Core.CursorSave.AwaitingModalMouseRelease = menuHost.Mouse.IsMainDown() || menuHost.Mouse.IsSecondaryDown();
        render.Input.ResetTransientState();

        if (savedRegion >= 0)
            render.Input.RestoreCursorRegion(savedRegion);

        onDismiss?.Invoke();
    }

    private ArenaFont? ResolveFont(PlayMessageFont font) => font switch
    {
        PlayMessageFont.FontA => menuHost.Ui.FontA ?? menuHost.Ui.ArenaFont,
        PlayMessageFont.Teeny => menuHost.Ui.TeenyFont ?? menuHost.Ui.ArenaFont,
        _ => menuHost.Ui.ArenaFont,
    };
}
