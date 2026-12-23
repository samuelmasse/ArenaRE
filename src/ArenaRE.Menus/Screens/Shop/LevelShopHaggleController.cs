namespace ArenaRE;

/// <summary>Starts <see cref="WorldHaggle"/> sessions and drives panel-based repair/identify negotiations.</summary>
[Level]
public class LevelShopHaggleController(
    AppMenuHost menuHost,
    WorldHaggle haggle,
    LevelShopServiceRenderer renderer,
    LevelShopRuntime runtime,
    LevelShopTransitions transitions,
    LevelShopHaggleCommitter committer,
    LevelShopStandardHaggleFlow standardFlow)
{
    /// <summary>Gets the classic insufficient-gold refusal text from the haggle service.</summary>
    public string NoGoldMessageText => haggle.NoGoldMessageText;

    /// <summary>Gets whether the active haggle flow is currently accepting typed offer digits.</summary>
    public bool IsTextEntryActive => HaggleRules.IsStandardDosHaggleMode(haggle.Status.Mode)
        ? runtime.Data.HaggleFlow.Phase == ShopHagglePhase.EnterOffer
        : runtime.Data.HaggleFlow.CanCounterOffer;

    /// <summary>Starts a new <see cref="WorldHaggle"/> session and opens the haggle overlay.</summary>
    public void BeginHaggle(
        ShopHagglePurpose purpose,
        int targetIndex,
        int quantity,
        HaggleStartRequest request,
        string title)
    {
        ref var modal = ref runtime.Data.HaggleModal;
        ref var flow = ref runtime.Data.HaggleFlow;
        modal.Purpose = purpose;
        modal.TargetIndex = targetIndex;
        modal.Quantity = quantity;
        modal.Title = title;
        runtime.Data.InputBuffer.Clear();

        var step = haggle.BeginSession(request);
        modal.Dialogue = step.MerchantLine;
        flow.DialoguePages = step.DialoguePages;
        flow.PageIndex = 0;
        flow.CanCounterOffer = step.Pricing.CanCounterOffer;
        flow.Phase = ShopHagglePhase.Menu;
        flow.PressKeyExits = false;
        flow.PendingConfirmStep = default;

        if (step.DealClosed)
        {
            HandleHaggleStepResult(step);
            return;
        }

        runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.Haggle;
    }

    /// <summary>Polls input for the active haggle overlay (classic strip or repair/identify panel).</summary>
    public void UpdateHaggleOverlay()
    {
        if (HaggleRules.IsStandardDosHaggleMode(haggle.Status.Mode))
        {
            standardFlow.Update();
            return;
        }

        UpdatePanelHaggleOverlay();
    }

    /// <summary>Accepts the merchant's current asking/offered price directly for Modern UI.</summary>
    public void ModernAcceptCurrentPrice() => HandleHaggleStepResult(haggle.AcceptCurrentPrice());

    /// <summary>Submits a numeric gold or repair-days counter-offer directly for Modern UI.</summary>
    public void ModernSubmitOffer(uint offerValue)
    {
        var step = haggle.Status.Mode == HaggleMode.Repair && runtime.Data.HaggleFlow.RepairDaysMode
            ? haggle.SubmitRepairDaysOffer((ushort)Math.Clamp(offerValue, 1u, ushort.MaxValue))
            : haggle.SubmitOfferText(offerValue.ToString(CultureInfo.InvariantCulture));
        HandleHaggleStepResult(step);
    }

    /// <summary>Walks away from the active haggle negotiation for Modern UI.</summary>
    public void ModernWalkAway() => HandleHaggleStepResult(haggle.WalkAway());

    /// <summary>Toggles repair gold vs repair days mode during blacksmith repair haggling.</summary>
    public void ModernToggleRepairDays()
    {
        if (haggle.Status.Mode == HaggleMode.Repair)
            runtime.Data.HaggleFlow.RepairDaysMode = !runtime.Data.HaggleFlow.RepairDaysMode;
    }

    private void UpdatePanelHaggleOverlay()
    {
        var keyboard = menuHost.Keyboard;
        var mouse = menuHost.Mouse;
        var canClick = menuHost.CanAcceptRawClick;
        var cursorPos = runtime.Data.Nav.CursorPos;
        ref var flow = ref runtime.Data.HaggleFlow;
        ref readonly var hits = ref renderer.Hits.Haggle;

        if (keyboard.IsKeyPressed(Keys.Escape) || (canClick && mouse.IsSecondaryPressed()))
        {
            HandleHaggleStepResult(haggle.WalkAway());
            return;
        }

        if (flow.CanCounterOffer)
            ShopInputHelper.PollNumericDigits(keyboard, runtime.Data.InputBuffer, HaggleRules.OfferMaxDigits);

        var clicked = canClick && mouse.IsMainPressed();

        if (haggle.Status.Mode == HaggleMode.Repair
            && (keyboard.IsKeyPressed(Keys.Tab) || (clicked && AppMenuHost.ContainsInclusive(hits.AltRect, cursorPos))))
        {
            flow.RepairDaysMode = !flow.RepairDaysMode;
            runtime.Data.InputBuffer.Clear();
            return;
        }

        if (clicked && AppMenuHost.ContainsInclusive(hits.WalkAwayRect, cursorPos))
        {
            HandleHaggleStepResult(haggle.WalkAway());
            return;
        }

        if (keyboard.IsKeyPressed(Keys.A) || (clicked && AppMenuHost.ContainsInclusive(hits.AcceptRect, cursorPos)))
        {
            HandleHaggleStepResult(haggle.AcceptCurrentPrice());
            return;
        }

        if (flow.CanCounterOffer
            && (keyboard.IsKeyPressed(Keys.Enter)
                || keyboard.IsKeyPressed(Keys.KeypadEnter)
                || (clicked && AppMenuHost.ContainsInclusive(hits.SubmitRect, cursorPos))))
        {
            SubmitPanelHaggleOffer(flow.RepairDaysMode);
        }
    }

    private void SubmitPanelHaggleOffer(bool repairDaysMode)
    {
        var inputBuffer = runtime.Data.InputBuffer;
        var raw = inputBuffer.ToString();

        if (string.IsNullOrEmpty(raw))
        {
            HandleHaggleStepResult(haggle.AcceptCurrentPrice());
            return;
        }

        HaggleStepResult step;

        if (haggle.Status.Mode == HaggleMode.Repair && repairDaysMode)
        {
            var desiredDays = (ushort)Math.Clamp(HaggleRules.ParseDosDecimal(raw), 1u, ushort.MaxValue);
            step = haggle.SubmitRepairDaysOffer(desiredDays);
        }
        else step = haggle.SubmitOfferText(raw);

        inputBuffer.Clear();
        HandleHaggleStepResult(step);
    }

    private void HandleHaggleStepResult(HaggleStepResult step)
    {
        ref var modal = ref runtime.Data.HaggleModal;
        ref var flow = ref runtime.Data.HaggleFlow;
        ref var nav = ref runtime.Data.Nav;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        modal.Dialogue = step.MerchantLine;
        flow.DialoguePages = step.DialoguePages;
        flow.PageIndex = 0;
        flow.CanCounterOffer = step.Pricing.CanCounterOffer;

        switch (step.Outcome)
        {
            case HaggleOutcome.Accepted:
                var isInformant = modal.Purpose == ShopHagglePurpose.TavernInformant;
                committer.CommitHaggleAccepted(step);
                var showModernConfirm = menuHost.IsModernUiActive && isInformant && nav.ActiveOverlay == ShopOverlayKind.None;

                if (showModernConfirm && !string.IsNullOrWhiteSpace(step.MerchantLine))
                    transitions.DissolveMessageBoxIn(step.MerchantLine, QuestRules.DefaultQuestTextColor, false);

                return;
            case HaggleOutcome.CounterOffer:
                return;
            case HaggleOutcome.InsufficientGold:
                if (step.DealClosed)
                {
                    CloseFailedHaggle(step, haggle.NoGoldMessageText, false);
                    return;
                }

                modal.Dialogue = string.IsNullOrWhiteSpace(step.MerchantLine) ? haggle.NoGoldMessageText : step.MerchantLine;
                return;
            case HaggleOutcome.InvalidOffer:
                modal.Dialogue = "Enter a valid numeric amount.";
                return;
            case HaggleOutcome.Refused:
                CloseFailedHaggle(step, $"{profile.MerchantName} refuses your terms.", false);
                return;
            case HaggleOutcome.WalkedAway:
                CloseFailedHaggle(step, "You break off the negotiation.", false);
                return;
            case HaggleOutcome.KickedOut:
                CloseFailedHaggle(step, $"{profile.MerchantName} loses patience and throws you out of {profile.BuildingTitle}!", true);
                return;
        }
    }

    private void CloseFailedHaggle(in HaggleStepResult step, string fallbackLine, bool kickOut)
    {
        ref var nav = ref runtime.Data.Nav;
        var isInformant = runtime.Data.HaggleModal.Purpose == ShopHagglePurpose.TavernInformant;
        nav.StatusMessage = string.IsNullOrWhiteSpace(step.MerchantLine) ? fallbackLine : step.MerchantLine;
        nav.ActiveOverlay = ShopOverlayKind.None;
        committer.FinalizeCancelledInformantIfNeeded(step.Pricing.FinalPrice);

        if (kickOut && !isInformant)
            transitions.ExitShopToLevel();
    }
}
