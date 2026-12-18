namespace ArenaRE;

/// <summary>Drives the 4-phase classic <c>MENUSCRN.IMG</c> haggle strip (<c>NEGOTBUT.IMG</c> / <c>YESNO.IMG</c>).</summary>
[Level]
public class LevelShopStandardHaggleFlow(
    AppMenuHost menuHost,
    WorldHaggle haggle,
    LevelShopServiceRenderer renderer,
    LevelShopRuntime runtime,
    LevelShopHaggleCommitter committer)
{
    /// <summary>Polls input for the active phase of standard classic haggling.</summary>
    public void Update()
    {
        var clicked = menuHost.Mouse.IsMainPressed();
        var rightClick = menuHost.Mouse.IsSecondaryPressed();

        switch (runtime.Data.HaggleFlow.Phase)
        {
            case ShopHagglePhase.Menu:
                UpdateMenu(clicked, rightClick);
                return;

            case ShopHagglePhase.EnterOffer:
                UpdateEnterOffer(rightClick);
                return;

            case ShopHagglePhase.Confirm:
                UpdateConfirm(clicked, rightClick);
                return;

            case ShopHagglePhase.PressKey:
                UpdatePressKey(clicked, rightClick);
                return;
        }
    }

    private void UpdateMenu(bool clicked, bool rightClick)
    {
        var keyboard = menuHost.Keyboard;
        var cursorPos = runtime.Data.Nav.CursorPos;
        ref var flow = ref runtime.Data.HaggleFlow;
        ref readonly var hits = ref renderer.Hits.Haggle;
        var useYesNo = !flow.CanCounterOffer;

        if (keyboard.IsKeyPressed(Keys.Escape) || rightClick)
        {
            Close(haggle.WalkAway());
            return;
        }

        var hitAccept = (clicked && AppMenuHost.ContainsInclusive(hits.AcceptRect, cursorPos))
            || keyboard.IsKeyPressed(useYesNo ? Keys.Y : Keys.A);
        var hitMiddle = (clicked && AppMenuHost.ContainsInclusive(hits.SubmitRect, cursorPos))
            || keyboard.IsKeyPressed(useYesNo ? Keys.N : Keys.C);
        var hitRight = (clicked && AppMenuHost.ContainsInclusive(hits.WalkAwayRect, cursorPos))
            || keyboard.IsKeyPressed(useYesNo ? Keys.C : Keys.R);

        if (hitAccept)
        {
            EnterConfirm(haggle.AcceptCurrentPrice());
            return;
        }

        if (hitMiddle)
        {
            if (useYesNo)
            {
                Close(haggle.WalkAway());
                return;
            }

            runtime.Data.InputBuffer.Clear();
            flow.Phase = ShopHagglePhase.EnterOffer;
            return;
        }

        if (hitRight)
            Close(haggle.WalkAway());
    }

    private void UpdateEnterOffer(bool rightClick)
    {
        var keyboard = menuHost.Keyboard;
        var inputBuffer = runtime.Data.InputBuffer;

        if (keyboard.IsKeyPressed(Keys.Escape) || rightClick)
        {
            inputBuffer.Clear();
            Close(haggle.WalkAway());
            return;
        }

        ShopInputHelper.PollNumericDigits(keyboard, inputBuffer, HaggleRules.OfferMaxDigits);

        if (!keyboard.IsKeyPressed(Keys.Enter) && !keyboard.IsKeyPressed(Keys.KeypadEnter))
            return;

        var raw = inputBuffer.ToString();
        inputBuffer.Clear();
        ApplyOfferResult(haggle.SubmitOfferText(raw));
    }

    private void ApplyOfferResult(HaggleStepResult step)
    {
        ref var modal = ref runtime.Data.HaggleModal;
        ref var flow = ref runtime.Data.HaggleFlow;

        switch (step.Outcome)
        {
            case HaggleOutcome.Accepted:
                EnterConfirm(step);
                return;

            case HaggleOutcome.CounterOffer:
                modal.Dialogue = step.MerchantLine;
                flow.CanCounterOffer = step.Pricing.CanCounterOffer;
                flow.Phase = ShopHagglePhase.Menu;
                return;

            case HaggleOutcome.Refused:
                modal.Dialogue = step.MerchantLine;
                flow.PressKeyExits = false;
                flow.Phase = ShopHagglePhase.PressKey;
                return;

            case HaggleOutcome.KickedOut:
                modal.Dialogue = step.MerchantLine;
                flow.PressKeyExits = true;
                flow.Phase = ShopHagglePhase.PressKey;
                return;

            case HaggleOutcome.InvalidOffer:
                flow.Phase = ShopHagglePhase.EnterOffer;
                return;

            default:
                Close(step);
                return;
        }
    }

    private void UpdateConfirm(bool clicked, bool rightClick)
    {
        var keyboard = menuHost.Keyboard;
        var cursorPos = runtime.Data.Nav.CursorPos;
        ref readonly var hits = ref renderer.Hits.Haggle;
        ref readonly var flow = ref runtime.Data.HaggleFlow;

        var hitYes = (clicked && AppMenuHost.ContainsInclusive(hits.AcceptRect, cursorPos))
            || keyboard.IsKeyPressed(Keys.Y)
            || keyboard.IsKeyPressed(Keys.Enter);
        var hitNo = (clicked && AppMenuHost.ContainsInclusive(hits.SubmitRect, cursorPos))
            || keyboard.IsKeyPressed(Keys.N);
        var hitCancel = (clicked && AppMenuHost.ContainsInclusive(hits.WalkAwayRect, cursorPos))
            || keyboard.IsKeyPressed(Keys.C)
            || keyboard.IsKeyPressed(Keys.Escape)
            || rightClick;

        if (hitYes)
        {
            runtime.Flags.LingeringHaggleButtonsImg = flow.CanCounterOffer ? "YESNO+NEGOTBUT" : "YESNO.IMG";
            committer.CommitHaggleAccepted(flow.PendingConfirmStep);
            return;
        }

        if (hitNo || hitCancel)
        {
            runtime.Flags.LingeringHaggleButtonsImg = flow.CanCounterOffer ? "YESNO+NEGOTBUT" : "YESNO.IMG";
            committer.FinalizeCancelledInformantIfNeeded(flow.PendingConfirmStep.Pricing.FinalPrice);
            ref var nav = ref runtime.Data.Nav;
            nav.ActiveOverlay = ShopOverlayKind.None;
            nav.ActiveMenuPage = ShopMenuPage.Root;
            nav.StatusMessage = string.Empty;
        }
    }

    private void UpdatePressKey(bool clicked, bool rightClick)
    {
        var keyboard = menuHost.Keyboard;

        if (!clicked && !rightClick
            && !keyboard.IsKeyPressed(Keys.Space)
            && !keyboard.IsKeyPressed(Keys.Enter)
            && !keyboard.IsKeyPressed(Keys.Escape))
        {
            return;
        }

        ref var flow = ref runtime.Data.HaggleFlow;

        if (flow.PressKeyExits)
        {
            committer.FinalizeCancelledInformantIfNeeded(0u);
            ref var nav = ref runtime.Data.Nav;
            nav.ActiveOverlay = ShopOverlayKind.None;
            nav.ActiveMenuPage = ShopMenuPage.Root;
            nav.StatusMessage = string.Empty;
            return;
        }

        runtime.Data.InputBuffer.Clear();
        flow.Phase = ShopHagglePhase.EnterOffer;
    }

    private void EnterConfirm(HaggleStepResult step)
    {
        ref var modal = ref runtime.Data.HaggleModal;
        ref var flow = ref runtime.Data.HaggleFlow;

        if (step.Outcome == HaggleOutcome.InsufficientGold)
        {
            modal.Dialogue = string.IsNullOrWhiteSpace(step.MerchantLine) ? haggle.NoGoldMessageText : step.MerchantLine;
            flow.PressKeyExits = true;
            flow.Phase = ShopHagglePhase.PressKey;
            return;
        }

        if (HaggleRules.IsInformantMode(haggle.Status.Mode))
        {
            committer.CommitHaggleAccepted(step);
            return;
        }

        flow.PendingConfirmStep = step;
        modal.Dialogue = step.MerchantLine;
        flow.Phase = ShopHagglePhase.Confirm;
    }

    private void Close(HaggleStepResult step)
    {
        committer.FinalizeCancelledInformantIfNeeded(step.Pricing.FinalPrice);
        ref var nav = ref runtime.Data.Nav;
        nav.ActiveOverlay = ShopOverlayKind.None;
        nav.ActiveMenuPage = ShopMenuPage.Root;
        nav.StatusMessage = string.Empty;
    }
}
