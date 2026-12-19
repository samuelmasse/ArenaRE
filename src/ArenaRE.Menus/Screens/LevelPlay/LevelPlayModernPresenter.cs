namespace ArenaRE;

/// <summary>Dispatches <see cref="LevelPlayState"/> presentation to <see cref="LevelModernRenderer"/> when Modern mode is active.</summary>
[Level]
public class LevelPlayModernPresenter(
    AppMenuHost menuHost,
    LevelPlaySimulationHub sim,
    LevelPlayRenderHub render,
    LevelPlayRuntime runtime)
{
    /// <summary>Attempts to render the active frame using the native-resolution Modern Vulkan 3D renderer.</summary>
    public bool TryRender(
        ClassicFramebuffer framebuffer,
        LevelPlayBuffers bufs,
        Action<ClassicFramebuffer, LevelPlayBuffers> ensureInitialWorld,
        Action<ClassicFramebuffer, LevelPlayBuffers, bool> renderModal)
    {
        var modern = render.ModernRenderer;

        if (!menuHost.RenderSettings.IsModern || modern == null || !modern.CanRender)
            return false;

        var isDissolving = menuHost.Dissolve.IsActive;

        if (!isDissolving && !runtime.Core.CursorFrame.HasRenderedWorldFrame)
            ensureInitialWorld(framebuffer, bufs);

        var modal = runtime.Core.Selection.Modal;
        var isModalOpen = modal != ActivePlayModal.None;
        var isFullModal = !isDissolving && modal is ActivePlayModal.Options or ActivePlayModal.QuitConfirm;

        if (isDissolving)
            menuHost.Dissolve.ApplyTo(framebuffer);
        else if (isModalOpen)
            renderModal(framebuffer, bufs, isFullModal);
        else bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);

        var fade = bufs.Fade;
        var palette = fade.ResolvePaletteRgba8(framebuffer);
        var blankViewport = !isModalOpen && !isDissolving
            && (fade.IsBlackHold || (fade.IsFadingOut && IsViewportBlanked(bufs.WorldHudNoCursorPixels)));
        var overlayInput = BuildOverlayInput(framebuffer, fade, modal, isModalOpen, isFullModal, isDissolving, blankViewport);
        var interpAlpha = isModalOpen || isDissolving || fade.IsFading || fade.IsFadingOut
            ? 0f
            : Math.Clamp((float)(runtime.Core.Timing.FrameAccumulatorSeconds / LevelSimulation.SecondsPerGameFrame), 0f, 1f);
        var useMessageBoxBuffers = isDissolving || modal == ActivePlayModal.MessageBox;
        ReadOnlySpan<byte> modalSource = useMessageBoxBuffers ? runtime.ModalBuffers.ModalBoxPixels : framebuffer.Pixels;
        ReadOnlySpan<byte> preModalWorld = useMessageBoxBuffers ? bufs.ModalBackdropPixels : bufs.WorldHudNoCursorPixels;
        modern.RenderFrame(
            in overlayInput,
            modalSource,
            preModalWorld,
            menuHost.Dissolve.RevealMask,
            palette,
            render.Renderer3D.DetailRings,
            interpAlpha);
        return true;
    }

    private ModernOverlayFrameInput BuildOverlayInput(
        ClassicFramebuffer framebuffer,
        ClassicPaletteFade fade,
        ActivePlayModal modal,
        bool isModalOpen,
        bool isFullModal,
        bool isDissolving,
        bool blankViewport)
    {
        var (drawCursor, cursorPos, cursorRegion) = ResolveModernCursor(fade);
        var hideModalCursor = isDissolving
            || modal is ActivePlayModal.CampHoursPrompt
                or ActivePlayModal.StatusDetail
                or ActivePlayModal.MessageBox
                or ActivePlayModal.RiddlePrompt;
        var effectiveDrawCursor = isModalOpen || isDissolving ? (!isFullModal && !hideModalCursor) : drawCursor;
        var effectiveCursorPos = isModalOpen ? render.Input.CursorPosition : cursorPos;
        return new(
            framebuffer,
            effectiveCursorPos,
            isModalOpen ? -1 : cursorRegion,
            DrawLiveOverlays: !fade.IsFadingOut && !fade.IsBlackHold,
            DrawWeapon: sim.Motor.IsWeaponDrawn,
            DrawCursor: effectiveDrawCursor,
            IsModalOpen: isModalOpen,
            IsFullViewportModal: isFullModal,
            IsDissolving: isDissolving,
            IsDissolvingOut: runtime.Modal.DissolveFlags.ModalDissolvingOut,
            BlankViewport: blankViewport,
            PrePhysicsTile: null);
    }

    private static bool IsViewportBlanked(byte[] pixels) =>
        pixels.AsSpan(0, LevelClassicHudRenderer.HudTopY * ClassicFramebuffer.Width).IndexOfAnyExcept((byte)0) < 0;

    private (bool Visible, Vec2i Pos, int Region) ResolveModernCursor(ClassicPaletteFade fade)
    {
        ref readonly var cf = ref runtime.Core.CursorFrame;
        ref readonly var cs = ref runtime.Core.CursorSave;

        if (fade.IsFadingIn || fade.IsBlackHold || cf.SuppressCursorUntilNextTick)
            return (false, Vec2i.Zero, -1);

        if (!cf.LastTickSuppressViewportCursor)
        {
            if (render.Input.CursorPosition.Y < LevelClassicHudRenderer.HudTopY || !cs.LastTickHudErasedBarCursor)
            {
                var region = fade.IsFadingOut || fade.IsFullHold ? cs.SavedFadeCursorRegion : render.Input.ActiveCursorRegion;
                return (true, render.Input.CursorPosition, region);
            }

            return (false, Vec2i.Zero, -1);
        }

        return cf.BarCursorShown ? (true, cf.BarCursorPos, -1) : (false, Vec2i.Zero, -1);
    }
}
