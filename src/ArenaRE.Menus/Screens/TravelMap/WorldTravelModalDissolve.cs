namespace ArenaRE;

/// <summary>Owns pixel-dissolve buffers and rendering for Travel Map Journey Summary, Notice, and Search modals.</summary>
[World]
public class WorldTravelModalDissolve(
    AppMenuHost host,
    WorldTravelMapRuntime runtime,
    WorldTravelMapRenderer renderer)
{
    private readonly byte[] modalDissolveFromPixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] modalBackdropPixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] modalBoxPixels = new byte[ClassicFramebuffer.PixelCount];
    private Action? onModalDissolveOutComplete;

    /// <summary>Cancels any in-flight modal pixel dissolve.</summary>
    public void Cancel() => host.Dissolve.Cancel();

    /// <summary>Captures the province backdrop and dissolves the Journey Summary parchment box into view.</summary>
    public void StartJourneySummaryDissolve(
        int? dissolveFromHoveredIdx,
        in TravelDestinationState previousDestination,
        string noticeText)
    {
        runtime.Modal.NoticeText = noticeText;
        runtime.Modal.NoticeReturnsToLevel = false;

        if (host.IsModernUiActive)
        {
            WorldTravelMapModernTransitions.OpenJourneySummary(host, runtime);
            return;
        }

        var newHovered = runtime.View.HoveredLocationIdx;
        var newDestination = runtime.Destination;
        runtime.Destination = previousDestination;

        if (dissolveFromHoveredIdx.HasValue)
            runtime.View.HoveredLocationIdx = dissolveFromHoveredIdx.Value;

        renderer.RenderProvinceMap(true);
        host.Ui.DrawCursor(host.Screen, runtime.View.CursorPos);
        host.Screen.Pixels.CopyTo(modalDissolveFromPixels);
        runtime.Destination = newDestination;
        runtime.View.HoveredLocationIdx = newHovered;
        renderer.RenderProvinceMap(false);
        host.Screen.Pixels.CopyTo(modalBackdropPixels);

        BeginParchmentBoxDissolve(noticeText, TravelPhase.JourneySummary, false);
    }

    /// <summary>Dissolves the Journey Summary box over the previously saved province backdrop (used by Find).</summary>
    public void StartJourneySummaryDissolveFromBackdrop(string noticeText)
    {
        runtime.Modal.NoticeText = noticeText;
        runtime.Modal.NoticeReturnsToLevel = false;

        if (host.IsModernUiActive)
        {
            WorldTravelMapModernTransitions.OpenJourneySummary(host, runtime);
            return;
        }

        modalBackdropPixels.AsSpan().CopyTo(modalDissolveFromPixels);
        modalBackdropPixels.AsSpan().CopyTo(host.Screen.Pixels);
        BeginParchmentBoxDissolve(noticeText, TravelPhase.JourneySummary, false);
    }

    /// <summary>Captures the province backdrop and dissolves a province-level notice parchment box into view.</summary>
    public void StartProvinceNoticeDissolve(string noticeText)
    {
        runtime.Modal.NoticeText = noticeText;
        runtime.Modal.NoticeReturnsToLevel = false;

        if (host.IsModernUiActive)
        {
            runtime.View.Phase = TravelPhase.RefusalNotice;
            runtime.Transition.ModalDissolvingOut = false;
            host.Dissolve.Cancel();
            return;
        }

        CaptureCurrentProvinceBackdrop(true);
        BeginParchmentBoxDissolve(noticeText, TravelPhase.RefusalNotice, false);
    }

    /// <summary>Captures the province backdrop and dissolves the Find-location parchment prompt into view.</summary>
    public void StartSearchInputDissolve(string promptText)
    {
        if (host.IsModernUiActive)
        {
            runtime.View.Phase = TravelPhase.SearchInput;
            runtime.Transition.ModalDissolvingOut = false;
            host.Dissolve.Cancel();
            return;
        }

        CaptureCurrentProvinceBackdrop(true);
        var formatted = $"{promptText}\r{new string(' ', 37)}\r";
        host.Ui.DrawMessageBox(
            host.Screen, host.Ui.ParchTiles, host.Ui.ArenaFont, formatted,
            WorldTravelMapRenderer.MapDefaultTextColor, 10, true, true, 0, 0, 0, ClassicFramebuffer.Height);
        host.Screen.Pixels.CopyTo(modalBoxPixels);

        onModalDissolveOutComplete = null;
        runtime.View.Phase = TravelPhase.SearchInput;
        runtime.Transition.ModalDissolvingOut = false;
        runtime.Transition.AwaitingModalMouseRelease = host.Mouse.IsMainDown() || host.Mouse.IsSecondaryDown();
        host.Dissolve.Start(modalDissolveFromPixels, modalBoxPixels);
    }

    /// <summary>
    /// Dissolves the Find-location parchment box back out to the province backdrop, then runs <paramref name="onComplete"/>.
    /// </summary>
    public void StartSearchInputDismiss(Action? drawTypedText, Action? onComplete)
    {
        if (host.IsModernUiActive)
        {
            runtime.Transition.ModalDissolvingOut = false;
            host.Dissolve.Cancel();

            if (onComplete != null)
                onComplete();
            else runtime.View.Phase = TravelPhase.ProvinceMap;

            return;
        }

        modalBoxPixels.AsSpan().CopyTo(host.Screen.Pixels);
        drawTypedText?.Invoke();
        host.Screen.Pixels.CopyTo(modalDissolveFromPixels);
        onModalDissolveOutComplete = onComplete;
        runtime.Transition.ModalDissolvingOut = true;
        runtime.Transition.AwaitingModalMouseRelease = host.Mouse.IsMainDown() || host.Mouse.IsSecondaryDown();
        host.Dissolve.Start(modalDissolveFromPixels, modalBackdropPixels);
    }

    /// <summary>Captures the overland travel backdrop and dissolves a quest-expiration parchment notice into view.</summary>
    public void StartTravelExpiryDissolve(int animFrame, string noticeText)
    {
        runtime.Transition.TravelAnimFrame = animFrame;
        runtime.Transition.HoldBlackVram = false;
        runtime.Modal.ArrivalText = noticeText;
        runtime.Modal.NoticeText = noticeText;

        if (host.IsModernUiActive)
        {
            runtime.View.Phase = TravelPhase.ArrivalNotice;
            runtime.Transition.ModalDissolvingOut = false;
            host.Dissolve.Cancel();
            return;
        }

        renderer.RenderTravelingFrame();
        host.Screen.Pixels.CopyTo(modalBackdropPixels);
        host.Screen.Pixels.CopyTo(modalDissolveFromPixels);
        BeginParchmentBoxDissolve(noticeText, TravelPhase.ArrivalNotice, true);
    }

    /// <summary>Dissolves an overland quest-expiration parchment notice back out to the traveling frame.</summary>
    public void StartTravelExpiryDismiss(Action onComplete)
    {
        if (host.IsModernUiActive)
        {
            runtime.Transition.ModalDissolvingOut = false;
            host.Dissolve.Cancel();
            onComplete();
            return;
        }

        onModalDissolveOutComplete = onComplete;
        runtime.Transition.ModalDissolvingOut = true;
        runtime.Transition.AwaitingModalMouseRelease = host.Mouse.IsMainDown() || host.Mouse.IsSecondaryDown();
        host.Dissolve.Start(modalBoxPixels, modalBackdropPixels);
    }

    /// <summary>Begins dissolving the Journey Summary parchment box back out to the province map.</summary>
    public void StartJourneySummaryDismiss()
    {
        if (host.IsModernUiActive)
        {
            WorldTravelMapModernTransitions.DismissJourneySummary(host, runtime);
            return;
        }

        onModalDissolveOutComplete = null;
        runtime.Transition.ModalDissolvingOut = true;
        runtime.Transition.AwaitingModalMouseRelease = host.Mouse.IsMainDown() || host.Mouse.IsSecondaryDown();
        host.Dissolve.Start(modalBoxPixels, modalBackdropPixels);
    }

    /// <summary>Steps an active modal pixel dissolve and invokes any queued completion callback.</summary>
    public void StepModalDissolve(double delta)
    {
        var controls = host.Controls;
        var skipPressed = (!runtime.Transition.AwaitingModalMouseRelease
                && host.CanAcceptRawClick
                && (host.Mouse.IsMainPressed() || host.Mouse.IsSecondaryPressed()))
            || controls.MenuAdvance.WasPressed
            || controls.MenuConfirm.WasPressed
            || controls.MenuCancel.WasPressed;
        var done = skipPressed ? FinishDissolveImmediate() : host.Dissolve.Update(delta);

        if (!done)
            return;

        if (runtime.Transition.ModalDissolvingOut)
        {
            runtime.Transition.ModalDissolvingOut = false;
            modalBackdropPixels.AsSpan().CopyTo(host.Screen.Pixels);
            runtime.Transition.AwaitingModalMouseRelease = host.Mouse.IsMainDown() || host.Mouse.IsSecondaryDown();
            var nextAction = onModalDissolveOutComplete;
            onModalDissolveOutComplete = null;

            if (nextAction != null)
            {
                nextAction();
                return;
            }

            runtime.View.Phase = TravelPhase.ProvinceMap;
            runtime.View.BlinkCounter++;
            return;
        }

        modalBoxPixels.AsSpan().CopyTo(host.Screen.Pixels);
        runtime.Transition.AwaitingModalMouseRelease = host.Mouse.IsMainDown() || host.Mouse.IsSecondaryDown();
    }

    /// <summary>Renders classic province-modal dissolve/box phases when active; returns true if presented.</summary>
    public bool TryRenderModalPhase(Action? drawSearchInputText)
    {
        if (host.IsModernUiActive)
            return false;

        var isProvinceModal = runtime.View.Phase == TravelPhase.JourneySummary
            || runtime.View.Phase == TravelPhase.SearchInput
            || (runtime.View.Phase == TravelPhase.RefusalNotice && runtime.View.SelectedProvince >= 0)
            || (runtime.View.Phase == TravelPhase.ArrivalNotice && runtime.PendingArrivalAfterExpiry.HasValue);

        if (!isProvinceModal)
            return false;

        if (host.Dissolve.IsActive)
            host.Dissolve.ApplyTo(host.Screen);
        else
        {
            modalBoxPixels.AsSpan().CopyTo(host.Screen.Pixels);

            if (runtime.View.Phase == TravelPhase.SearchInput)
                drawSearchInputText?.Invoke();
        }

        host.Presenter.Present(host.Screen, runtime.Fade);
        return true;
    }

    private void CaptureCurrentProvinceBackdrop(bool drawDestinationBlink)
    {
        renderer.RenderProvinceMap(drawDestinationBlink);
        host.Screen.Pixels.CopyTo(modalBackdropPixels);
        host.Ui.DrawCursor(host.Screen, runtime.View.CursorPos);
        host.Screen.Pixels.CopyTo(modalDissolveFromPixels);
        modalBackdropPixels.AsSpan().CopyTo(host.Screen.Pixels);
    }

    private void BeginParchmentBoxDissolve(string noticeText, TravelPhase targetPhase, bool leftAlignLines)
    {
        var boxRect = host.Ui.DrawMessageBox(
            host.Screen, host.Ui.ParchTiles, host.Ui.ArenaFont, noticeText,
            WorldTravelMapRenderer.MapDefaultTextColor, 5, true, true, 0, 0, 0,
            ClassicFramebuffer.Height, leftAlignLines);
        host.Screen.Pixels.CopyTo(modalBoxPixels);
        PreserveShortBoxOvershootRowsInBackdrop(boxRect, noticeText);

        onModalDissolveOutComplete = null;
        runtime.View.Phase = targetPhase;
        runtime.Transition.ModalDissolvingOut = false;
        runtime.Transition.AwaitingModalMouseRelease = host.Mouse.IsMainDown() || host.Mouse.IsSecondaryDown();
        host.Dissolve.Start(modalDissolveFromPixels, modalBoxPixels);
    }

    private void PreserveShortBoxOvershootRowsInBackdrop(Box2i boxRect, string text)
    {
        if (host.Ui.ParchTiles is not { Frames.Count: >= 9 } tiles || host.Ui.ArenaFont is not { } font)
            return;

        var tileH = tiles.Frames[0].Size.Y;
        var measured = ClassicUiTextFormatter.MeasureFormattedMessageSize(font, text, 0, 1);
        var rawH = Math.Max(font.Height + 1, measured.Y) + 10;
        var snappedH = ((rawH + tileH - 1) / tileH) * tileH;

        if (snappedH >= boxRect.Size.Y)
            return;

        var startY = Math.Clamp(boxRect.Min.Y + snappedH, 0, ClassicFramebuffer.Height);
        var endY = Math.Clamp(boxRect.Max.Y, startY, ClassicFramebuffer.Height);
        var startX = Math.Clamp(boxRect.Min.X, 0, ClassicFramebuffer.Width);
        var copyW = Math.Clamp(boxRect.Max.X, startX, ClassicFramebuffer.Width) - startX;

        if (copyW <= 0)
            return;

        for (var y = startY; y < endY; y++)
        {
            var off = y * ClassicFramebuffer.Width + startX;
            modalBoxPixels.AsSpan(off, copyW).CopyTo(modalBackdropPixels.AsSpan(off, copyW));
        }
    }

    private bool FinishDissolveImmediate()
    {
        host.Dissolve.Finish(host.Screen);
        return true;
    }
}
