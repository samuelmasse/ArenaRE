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
        var canClick = menuHost.CanAcceptRawClick;
        var clicked = canClick && menuHost.Mouse.IsMainPressed();
        var rightClick = canClick && menuHost.Mouse.IsSecondaryPressed();
        ref readonly var flow = ref runtime.Data.HaggleFlow;

        if (flow.Phase != ShopHagglePhase.EnterOffer && flow.HasMorePages)
        {
            if (clicked || rightClick)
                AdvanceDialoguePage();

            return;
        }

        switch (flow.Phase)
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
        var controls = menuHost.Controls;
        var keyboard = menuHost.Keyboard;
        var cursorPos = runtime.Data.Nav.CursorPos;
        ref var flow = ref runtime.Data.HaggleFlow;
        ref readonly var hits = ref renderer.Hits.Haggle;
        var useYesNo = !flow.CanCounterOffer;

        if (controls.MenuCancel.WasPressed || rightClick)
        {
            Close(haggle.WalkAway());
            return;
        }

        var hitAccept = (clicked && AppMenuHost.ContainsInclusive(hits.AcceptRect, cursorPos))
            || (useYesNo ? controls.MenuYes.WasPressed : keyboard.IsKeyPressed(Keys.A));
        var hitMiddle = (clicked && AppMenuHost.ContainsInclusive(hits.SubmitRect, cursorPos))
            || (useYesNo ? controls.MenuNo.WasPressed : keyboard.IsKeyPressed(Keys.C));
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
            flow.DialoguePages = null;
            flow.PageIndex = 0;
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
        ref var flow = ref runtime.Data.HaggleFlow;

        switch (step.Outcome)
        {
            case HaggleOutcome.Accepted:
                EnterConfirm(step);
                return;

            case HaggleOutcome.CounterOffer:
                SetDialogue(step.MerchantLine, step.DialoguePages);
                flow.CanCounterOffer = step.Pricing.CanCounterOffer;
                flow.Phase = ShopHagglePhase.Menu;
                return;

            case HaggleOutcome.Refused:
                SetDialogue(step.MerchantLine, step.DialoguePages);
                flow.PressKeyExits = false;
                flow.Phase = ShopHagglePhase.PressKey;
                return;

            case HaggleOutcome.KickedOut:
                SetDialogue(step.MerchantLine, step.DialoguePages);
                flow.PressKeyExits = true;
                flow.Phase = ShopHagglePhase.PressKey;
                return;

            case HaggleOutcome.InvalidOffer:
                flow.DialoguePages = null;
                flow.PageIndex = 0;
                flow.Phase = ShopHagglePhase.EnterOffer;
                return;

            default:
                Close(step);
                return;
        }
    }

    private void UpdateConfirm(bool clicked, bool rightClick)
    {
        var controls = menuHost.Controls;
        var keyboard = menuHost.Keyboard;
        var cursorPos = runtime.Data.Nav.CursorPos;
        ref readonly var hits = ref renderer.Hits.Haggle;
        ref readonly var flow = ref runtime.Data.HaggleFlow;

        if (HaggleRules.IsInformantMode(haggle.Status.Mode))
        {
            var keyDismiss = controls.MenuAdvance.WasPressed || controls.MenuConfirm.WasPressed || controls.MenuCancel.WasPressed;

            if (!clicked && !rightClick && !keyDismiss)
                return;

            runtime.Flags.LingeringHaggleButtonsImg = "NEGOTBUT.IMG";
            committer.CommitHaggleAccepted(flow.PendingConfirmStep);
            return;
        }

        var hitYes = (clicked && AppMenuHost.ContainsInclusive(hits.AcceptRect, cursorPos))
            || controls.MenuYes.WasPressed
            || controls.MenuConfirm.WasPressed;
        var hitNo = (clicked && AppMenuHost.ContainsInclusive(hits.SubmitRect, cursorPos))
            || controls.MenuNo.WasPressed;
        var hitCancel = (clicked && AppMenuHost.ContainsInclusive(hits.WalkAwayRect, cursorPos))
            || keyboard.IsKeyPressed(Keys.C)
            || controls.MenuCancel.WasPressed
            || rightClick;

        if (hitYes)
        {
            runtime.Flags.LingeringHaggleButtonsImg = "YESNO+NEGOTBUT";
            committer.CommitHaggleAccepted(flow.PendingConfirmStep);
            return;
        }

        if (hitNo || hitCancel)
        {
            runtime.Flags.LingeringHaggleButtonsImg = "YESNO+NEGOTBUT";
            ref var nav = ref runtime.Data.Nav;
            nav.ActiveOverlay = ShopOverlayKind.None;
            nav.ActiveMenuPage = ShopMenuPage.Root;
            nav.StatusMessage = string.Empty;
            committer.FinalizeCancelledInformantIfNeeded(flow.PendingConfirmStep.Pricing.FinalPrice);
        }
    }

    private void UpdatePressKey(bool clicked, bool rightClick)
    {
        var controls = menuHost.Controls;
        var keyDismiss = controls.MenuAdvance.WasPressed || controls.MenuConfirm.WasPressed || controls.MenuCancel.WasPressed;

        if (!clicked && !rightClick && !keyDismiss)
            return;

        ref var flow = ref runtime.Data.HaggleFlow;

        if (flow.PressKeyExits)
        {
            SetLingeringButtons(!flow.CanCounterOffer);

            ref var nav = ref runtime.Data.Nav;
            nav.ActiveOverlay = ShopOverlayKind.None;
            nav.ActiveMenuPage = ShopMenuPage.Root;
            nav.StatusMessage = string.Empty;
            committer.FinalizeCancelledInformantIfNeeded(0u);
            return;
        }

        runtime.Data.InputBuffer.Clear();
        flow.DialoguePages = null;
        flow.PageIndex = 0;
        flow.Phase = ShopHagglePhase.EnterOffer;
    }

    private void EnterConfirm(HaggleStepResult step)
    {
        ref var flow = ref runtime.Data.HaggleFlow;

        if (step.Outcome == HaggleOutcome.InsufficientGold)
        {
            var hasMerchantLine = !string.IsNullOrWhiteSpace(step.MerchantLine);
            var noGoldLine = hasMerchantLine ? step.MerchantLine : haggle.NoGoldMessageText;
            var noGoldPages = hasMerchantLine
                ? step.DialoguePages
                : HaggleRules.SplitDialogLines(noGoldLine, HaggleRules.DialogLinesPerPage).Pages;
            SetDialogue(noGoldLine, noGoldPages);
            flow.PressKeyExits = true;
            flow.Phase = ShopHagglePhase.PressKey;
            return;
        }

        flow.PendingConfirmStep = step;
        SetDialogue(step.MerchantLine, step.DialoguePages);
        flow.Phase = ShopHagglePhase.Confirm;
    }

    private void Close(HaggleStepResult step)
    {
        var isInformant = HaggleRules.IsInformantMode(haggle.Status.Mode);

        if (isInformant && !string.IsNullOrEmpty(step.MerchantLine))
        {
            ref var flow = ref runtime.Data.HaggleFlow;
            SetDialogue(step.MerchantLine, step.DialoguePages);
            flow.PressKeyExits = true;
            flow.Phase = ShopHagglePhase.PressKey;
            return;
        }

        SetLingeringButtons(!runtime.Data.HaggleFlow.CanCounterOffer);

        ref var nav = ref runtime.Data.Nav;
        nav.ActiveOverlay = ShopOverlayKind.None;
        nav.ActiveMenuPage = ShopMenuPage.Root;
        nav.StatusMessage = string.Empty;
        committer.FinalizeCancelledInformantIfNeeded(step.Pricing.FinalPrice);
    }

    private void SetLingeringButtons(bool usedYesNo)
    {
        var current = runtime.Flags.LingeringHaggleButtonsImg;
        var drawn = usedYesNo ? "YESNO.IMG" : "NEGOTBUT.IMG";

        if (string.IsNullOrEmpty(current) || current == drawn)
            runtime.Flags.LingeringHaggleButtonsImg = drawn;
        else runtime.Flags.LingeringHaggleButtonsImg = "YESNO+NEGOTBUT";
    }

    private void SetDialogue(string text, IReadOnlyList<string> pages)
    {
        ref var flow = ref runtime.Data.HaggleFlow;
        flow.DialoguePages = pages;
        flow.PageIndex = 0;
        runtime.Data.HaggleModal.Dialogue = text;
    }

    private void AdvanceDialoguePage()
    {
        ref var flow = ref runtime.Data.HaggleFlow;
        var pages = flow.DialoguePages;

        if (pages == null || flow.PageIndex + 1 >= pages.Count)
            return;

        flow.PageIndex++;
        runtime.Data.HaggleModal.Dialogue = JoinRemainingPages(pages, flow.PageIndex);
    }

    private static string JoinRemainingPages(IReadOnlyList<string> pages, int startIndex)
    {
        if (startIndex >= pages.Count)
            return string.Empty;

        if (startIndex == pages.Count - 1)
            return pages[startIndex];

        var sb = new StringBuilder();

        for (var i = startIndex; i < pages.Count; i++)
        {
            if (i > startIndex)
                sb.Append('\n');

            sb.Append(pages[i]);
        }

        return sb.ToString();
    }
}
