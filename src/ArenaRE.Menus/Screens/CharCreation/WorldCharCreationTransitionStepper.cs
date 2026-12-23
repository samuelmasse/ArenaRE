namespace ArenaRE;

/// <summary>Steps palette retrace waits, delayed attribute-arrow clicks, dissolves, and generic scroll preambles.</summary>
[World]
public class WorldCharCreationTransitionStepper(
    AppMenuHost host,
    AppCharCreationRenderer renderer,
    WorldCharCreationRuntime runtime)
{
    /// <summary>Advances pre-input retrace waits, delayed arrow-click timers, and palette fades; returns true if busy.</summary>
    public bool StepTimersAndFade(double delta)
    {
        if (StepSecondPaletteWait(delta))
            return true;

        if (StepPendingAttrClick(delta))
            return true;

        var wasFading = runtime.Fade.IsFading || runtime.Fade.IsFadingOut;
        runtime.Fade.Update(delta);
        return wasFading || runtime.Fade.IsFading || runtime.Fade.IsFadingOut;
    }

    /// <summary>Advances active pixel dissolves and optional generic scroll preambles; returns true if busy.</summary>
    public bool StepDissolveAndScroll(double delta, bool clicked)
    {
        if (host.Dissolve.IsActive)
        {
            StepDissolve(delta, clicked);
            return true;
        }

        if (runtime.ScrollAnim.IsPlayingGenericScroll)
        {
            UpdateGenericScrollPreamble(delta, clicked);
            return true;
        }

        return false;
    }

    /// <summary>Starts the optional <c>SCROLL.DFA</c> preamble animation when present in the archive.</summary>
    public void BeginGenericScrollIfAvailable()
    {
        if (renderer.Assets.GenericScrollDfaFrameCount > 0)
        {
            runtime.ScrollAnim.IsPlayingGenericScroll = true;
            runtime.ScrollAnim.GenericScrollFrame = 0;
            runtime.ScrollAnim.GenericScrollTimer = 0.0;
        }
        else runtime.ScrollAnim.IsPlayingGenericScroll = false;
    }

    private bool StepSecondPaletteWait(double delta)
    {
        if (runtime.Transitions.SecondPaletteWaitTimer <= 0.0)
            return false;

        runtime.Transitions.SecondPaletteWaitTimer -= Math.Max(0.0, delta);

        if (runtime.Transitions.SecondPaletteWaitTimer <= 1e-9)
        {
            runtime.Transitions.SecondPaletteWaitTimer = 0.0;
            runtime.Transitions.HoldClearedPaletteVram = false;
            var after = runtime.Transitions.PendingAfterSecondPaletteWait;
            runtime.Transitions.PendingAfterSecondPaletteWait = null;
            after?.Invoke();
        }

        return true;
    }

    private bool StepPendingAttrClick(double delta)
    {
        if (runtime.Sheet.PendingAttrClickTimer <= 0.0)
            return false;

        runtime.Sheet.PendingAttrClickTimer -= Math.Max(0.0, delta);

        if (runtime.Sheet.PendingAttrClickTimer <= 1e-9)
        {
            runtime.Sheet.PendingAttrClickTimer = 0.0;
            var clickDelta = runtime.Sheet.PendingAttrClickDelta;
            runtime.Sheet.PendingAttrClickDelta = 0;

            if (clickDelta > 0)
                runtime.Draft.TryIncrementAttribute(runtime.Sheet.SelectedAttr);
            else if (clickDelta < 0)
                runtime.Draft.TryDecrementAttribute(runtime.Sheet.SelectedAttr);
        }

        return true;
    }

    private void StepDissolve(double delta, bool clicked)
    {
        if (clicked || host.Controls.MenuAdvance.WasPressed || host.Controls.MenuConfirm.WasPressed)
        {
            if (clicked)
                runtime.Flow.AwaitingMouseRelease = true;

            host.Dissolve.Finish(host.Screen);
        }
        else host.Dissolve.Update(delta);

        if (!host.Dissolve.IsActive && runtime.Transitions.PendingAfterDissolve != null)
        {
            var next = runtime.Transitions.PendingAfterDissolve;
            runtime.Transitions.PendingAfterDissolve = null;
            next();
        }
    }

    private void UpdateGenericScrollPreamble(double delta, bool clicked)
    {
        var controls = host.Controls;
        var totalFrames = renderer.Assets.GenericScrollDfaFrameCount;

        if (totalFrames <= 0
            || clicked
            || controls.MenuAdvance.WasPressed
            || controls.MenuConfirm.WasPressed
            || controls.MenuCancel.WasPressed)
        {
            if (clicked)
                runtime.Flow.AwaitingMouseRelease = true;

            runtime.ScrollAnim.IsPlayingGenericScroll = false;
            return;
        }

        runtime.ScrollAnim.GenericScrollTimer += Math.Max(0.0, delta);

        while (runtime.ScrollAnim.GenericScrollTimer >= WorldClock.SecondsPerPitTick)
        {
            runtime.ScrollAnim.GenericScrollTimer -= WorldClock.SecondsPerPitTick;
            runtime.ScrollAnim.GenericScrollFrame++;

            if (runtime.ScrollAnim.GenericScrollFrame >= totalFrames)
            {
                runtime.ScrollAnim.IsPlayingGenericScroll = false;
                return;
            }
        }
    }
}
