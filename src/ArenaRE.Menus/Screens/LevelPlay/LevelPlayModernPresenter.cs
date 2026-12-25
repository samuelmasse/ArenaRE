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
        var (holdOpaqueVram, holdModalOverlay, holdBlankWithOverlays) = ResolveHoldFlags(isModalOpen, isDissolving);
        UpdateClassicSurfaceForModern(framebuffer, bufs, isDissolving, isModalOpen, isFullModal, renderModal);
        PresentModernFrame(
            modern, framebuffer, bufs, modal, isModalOpen, isFullModal,
            holdOpaqueVram, holdModalOverlay, holdBlankWithOverlays, isDissolving);
        return true;
    }

    private (bool HoldOpaqueVram, bool HoldModalOverlay, bool HoldBlankWithOverlays) ResolveHoldFlags(
        bool isModalOpen,
        bool isDissolving)
    {
        ref readonly var hold = ref runtime.Core.ModernHold;
        var holdOpaqueVram = hold.HoldOpaqueVramDuringModal
            || (!isModalOpen && !isDissolving && hold.HoldOpaqueVramUntilNextTick);
        var holdModalOverlay = !isModalOpen && !isDissolving && !holdOpaqueVram && hold.HoldModalOverlayUntilNextTick;
        var holdBlankWithOverlays = !isModalOpen
            && !isDissolving
            && !holdOpaqueVram
            && hold.HoldBlankViewportWithOverlaysUntilNextTick;
        return (holdOpaqueVram, holdModalOverlay, holdBlankWithOverlays);
    }

    private void UpdateClassicSurfaceForModern(
        ClassicFramebuffer framebuffer,
        LevelPlayBuffers bufs,
        bool isDissolving,
        bool isModalOpen,
        bool isFullModal,
        Action<ClassicFramebuffer, LevelPlayBuffers, bool> renderModal)
    {
        if (isDissolving)
            menuHost.Dissolve.ApplyTo(framebuffer);
        else if (isModalOpen)
            renderModal(framebuffer, bufs, isFullModal);
        else bufs.WorldHudNoCursorPixels.AsSpan().CopyTo(framebuffer.Pixels);
    }

    private void PresentModernFrame(
        LevelModernRenderer modern,
        ClassicFramebuffer framebuffer,
        LevelPlayBuffers bufs,
        ActivePlayModal modal,
        bool isModalOpen,
        bool isFullModal,
        bool holdOpaqueVram,
        bool holdModalOverlay,
        bool holdBlankWithOverlays,
        bool isDissolving)
    {
        var fade = bufs.Fade;
        var palette = fade.ResolvePaletteRgba8(framebuffer);
        var useMessageBoxBuffers = isDissolving || modal == ActivePlayModal.MessageBox;
        var useBackdropBuffer = useMessageBoxBuffers || modal == ActivePlayModal.RiddlePrompt || holdModalOverlay;
        var effectiveModalOpen = isModalOpen || holdModalOverlay;
        ReadOnlySpan<byte> modalSource = useMessageBoxBuffers ? runtime.ModalBuffers.ModalBoxPixels : framebuffer.Pixels;
        ReadOnlySpan<byte> preModalWorld = useBackdropBuffer ? bufs.ModalBackdropPixels : bufs.WorldHudNoCursorPixels;
        var baseBlankViewport = holdOpaqueVram
            || holdBlankWithOverlays
            || ((effectiveModalOpen || isDissolving)
                ? IsViewportBlanked(preModalWorld)
                : (fade.IsBlackHold || IsViewportBlanked(bufs.WorldHudNoCursorPixels)));
        var interpAlpha = effectiveModalOpen || holdOpaqueVram || isDissolving || fade.IsFading || fade.IsFadingOut
            ? 0f
            : Math.Clamp((float)(runtime.Core.Timing.FrameAccumulatorSeconds / LevelSimulation.SecondsPerGameFrame), 0f, 1f);

        if (menuHost.Overlay.IsModernUiOwningScreen)
        {
            var isRestingOrBlank = baseBlankViewport || sim.ClockAndRest.IsResting;
            var drawLive = !fade.IsBlackHold && !isRestingOrBlank;
            var drawWeapon = ShouldDrawFirstPersonOverlay(isRestingOrBlank);
            modern.RenderModernUiScene(
                palette, render.Renderer3D.DetailRings, interpAlpha,
                baseBlankViewport, drawLive, drawWeapon, sim.Motor.IsInBoat);
            return;
        }

        var overlayInput = BuildOverlayInput(
            framebuffer, fade, modal, effectiveModalOpen, isFullModal, holdOpaqueVram, holdModalOverlay,
            holdBlankWithOverlays, isDissolving, baseBlankViewport || isFullModal);
        modern.RenderFrame(
            in overlayInput, modalSource, preModalWorld, menuHost.Dissolve.SourcePixels,
            menuHost.Dissolve.RevealMask, palette, render.Renderer3D.DetailRings, interpAlpha);
    }

    private ModernOverlayFrameInput BuildOverlayInput(
        ClassicFramebuffer framebuffer,
        ClassicPaletteFade fade,
        ActivePlayModal modal,
        bool isModalOpen,
        bool isFullModal,
        bool holdOpaqueVram,
        bool holdModalOverlay,
        bool holdBlankWithOverlays,
        bool isDissolving,
        bool blankViewport)
    {
        var (drawCursor, cursorPos, viewportCursorPos, cursorRegion) = ResolveModernCursor(fade);
        var hideModalCursor = isDissolving
            || holdModalOverlay
            || modal is ActivePlayModal.CampHoursPrompt or ActivePlayModal.StatusDetail
                or ActivePlayModal.MessageBox or ActivePlayModal.RiddlePrompt;
        var effectiveDrawCursor = isModalOpen || isDissolving ? (!isFullModal && !hideModalCursor) : drawCursor;
        var effectiveCursorPos = isModalOpen ? render.Input.CursorPosition : cursorPos;
        var effectiveViewportCursorPos = isModalOpen ? render.Input.ViewportCursorPosition : viewportCursorPos;
        var restBannerText = ResolveRestBannerText(fade, isDissolving, modal);
        var dissolveFromBlack = isDissolving
            && !runtime.Modal.DissolveFlags.ModalDissolvingOut
            && menuHost.Dissolve.IsSourceViewportBlanked;
        var isRestingOrBlank = blankViewport || sim.ClockAndRest.IsResting || restBannerText != null;
        var deferHudBarPickerWeapon = modal is ActivePlayModal.SpellPicker or ActivePlayModal.UseItemPicker
            && runtime.Core.Selection.PendingPickerFromHudBar;
        var flags = BuildOverlayFlags(
            fade, modal, isModalOpen, isFullModal, holdOpaqueVram, holdBlankWithOverlays, isDissolving, blankViewport,
            effectiveDrawCursor, dissolveFromBlack, isRestingOrBlank, deferHudBarPickerWeapon);
        return new(
            framebuffer,
            effectiveCursorPos,
            effectiveViewportCursorPos,
            isModalOpen ? -1 : cursorRegion,
            flags,
            runtime.Core.ModernHold.LastPrePhysicsTile,
            restBannerText);
    }

    private ModernOverlayFlags BuildOverlayFlags(
        ClassicPaletteFade fade,
        ActivePlayModal modal,
        bool isModalOpen,
        bool isFullModal,
        bool holdOpaqueVram,
        bool holdBlankWithOverlays,
        bool isDissolving,
        bool blankViewport,
        bool effectiveDrawCursor,
        bool dissolveFromBlack,
        bool isRestingOrBlank,
        bool deferHudBarPickerWeapon)
    {
        var suppressForInitialFadeIn = fade.IsFadingIn
            && (!runtime.Core.CursorFrame.HasRenderedWorldFrame
                || runtime.Core.LoadFlags.HasPreviewOnlyFrame
                || runtime.Core.ModernHold.IsRawDrawPageFadeIn);
        var suppressLiveForModal = runtime.Core.ModernHold.SuppressLiveOverlaysDuringModal && (isModalOpen || isDissolving);
        var drawLive = !fade.IsBlackHold
            && !suppressForInitialFadeIn
            && !suppressLiveForModal
            && (!isRestingOrBlank || holdBlankWithOverlays);
        var drawWeapon = !suppressForInitialFadeIn
            && !deferHudBarPickerWeapon
            && ShouldDrawFirstPersonOverlay(isRestingOrBlank && !holdBlankWithOverlays);
        return (drawLive ? ModernOverlayFlags.DrawLiveOverlays : 0)
            | (drawWeapon ? ModernOverlayFlags.DrawWeapon : 0)
            | (effectiveDrawCursor ? ModernOverlayFlags.DrawCursor : 0)
            | (sim.Motor.IsInBoat ? ModernOverlayFlags.ExtendBoatEdges : 0)
            | (isModalOpen ? ModernOverlayFlags.IsModalOpen : 0)
            | (isFullModal ? ModernOverlayFlags.IsFullViewportModal : 0)
            | (isDissolving ? ModernOverlayFlags.IsDissolving : 0)
            | (runtime.Modal.DissolveFlags.ModalDissolvingOut ? ModernOverlayFlags.IsDissolvingOut : 0)
            | (blankViewport ? ModernOverlayFlags.BlankViewport : 0)
            | (holdOpaqueVram ? ModernOverlayFlags.PresentOpaqueFramebuffer : 0)
            | (ShouldHideCompass(modal, isModalOpen, dissolveFromBlack, suppressLiveForModal) ? ModernOverlayFlags.HideCompass : 0)
            | (dissolveFromBlack ? ModernOverlayFlags.DissolveFromBlack : 0);
    }

    private string? ResolveRestBannerText(ClassicPaletteFade fade, bool isDissolving, ActivePlayModal modal) =>
        sim.ClockAndRest.IsResting
            || fade.IsFullHold
            || fade.IsFadingOut
            || isDissolving
            || modal == ActivePlayModal.MessageBox
            ? runtime.Modal.RestState.ActiveRestBannerText
            : null;

    private bool ShouldHideCompass(
        ActivePlayModal modal, bool isModalOpen, bool dissolveFromBlack, bool suppressLiveForModal) =>
        suppressLiveForModal
        || modal is ActivePlayModal.RiddlePrompt or ActivePlayModal.SpellPicker or ActivePlayModal.UseItemPicker
            or ActivePlayModal.CampRest or ActivePlayModal.CampHoursPrompt or ActivePlayModal.StatusDetail
        || dissolveFromBlack
        || (isModalOpen && modal == ActivePlayModal.MessageBox && runtime.Modal.DissolveFlags.ModalDrawHudOnDismiss);

    private bool ShouldDrawFirstPersonOverlay(bool isRestingOrBlank) =>
        !isRestingOrBlank
        && (sim.Motor.IsWeaponDrawn
            || sim.Motor.IsInBoat
            || render.HudRenderer.SpellCastAnimTicks > 0
            || (render.HudRenderer.ExplicitDosWeaponFrame ?? -1) >= LevelClassicHudRenderer.WeaponFrameDrawStart);

    private static bool IsViewportBlanked(ReadOnlySpan<byte> pixels) =>
        pixels[..(LevelClassicHudRenderer.HudTopY * ClassicFramebuffer.Width)].IndexOfAnyExcept((byte)0) < 0;

    private (bool Visible, Vec2i Pos, Vec2i ViewportPos, int Region) ResolveModernCursor(ClassicPaletteFade fade)
    {
        ref readonly var cf = ref runtime.Core.CursorFrame;
        ref readonly var cs = ref runtime.Core.CursorSave;

        if (fade.IsFadingIn || fade.IsBlackHold || cf.SuppressCursorUntilNextTick)
            return (false, Vec2i.Zero, Vec2i.Zero, -1);

        if (!cf.LastTickSuppressViewportCursor)
        {
            if (render.Input.CursorPosition.Y < LevelClassicHudRenderer.HudTopY || !cs.LastTickHudErasedBarCursor)
            {
                var region = fade.IsFadingOut || fade.IsFullHold ? cs.SavedFadeCursorRegion : render.Input.ActiveCursorRegion;
                return (true, render.Input.CursorPosition, render.Input.ViewportCursorPosition, region);
            }

            return (false, Vec2i.Zero, Vec2i.Zero, -1);
        }

        return cf.BarCursorShown ? (true, cf.BarCursorPos, cf.BarCursorPos, -1) : (false, Vec2i.Zero, Vec2i.Zero, -1);
    }
}
