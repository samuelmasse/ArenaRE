namespace ArenaRE;

/// <summary>Handles Modern keyboard and controller input routing for <see cref="ModernShopData"/>.</summary>
public static class ModernShopInputHelper
{
    public static uint ComputeMaxNumericValue(int maxDigits)
    {
        var digits = Math.Clamp(maxDigits, 1, 6);
        uint max = 1u;

        for (var i = 0; i < digits; i++)
            max *= 10u;

        return max - 1u;
    }

    public static bool PollControls(
        ModernShopData data,
        AppModernControls modernControls,
        RootKeyboard keyboard,
        ModernMenuFocus menuFocus,
        in ShopRenderModel model,
        ref ModernShopSnap snap)
    {
        if (snap.Modal.HasModal)
            return PollModalControls(data, modernControls, keyboard, in model, ref snap);

        if (model.Overlay == ShopOverlayKind.Haggle)
        {
            PollHaggleControls(data, modernControls, keyboard, ref snap);
            return false;
        }

        if (model.Overlay == ShopOverlayKind.SpellPreview)
        {
            if (modernControls.MenuConfirm.WasPressed) data.ResolveSpellPreview(true);
            else if (modernControls.MenuCancel.WasPressed) data.ResolveSpellPreview(false);
            return false;
        }

        if (modernControls.MenuCancel.WasPressed)
        {
            data.BackOrLeave();
            return false;
        }

        var navY = modernControls.MenuNavigate.DigitalStep.Y;
        var moved = (navY != 0 && menuFocus.StepList(ref snap.Bind.ListScroll, navY))
            | snap.Bind.ListScroll.ScrollByStick(modernControls.MenuScroll.Value.Y, 1f / 60f);

        if (modernControls.MenuConfirm.WasPressed && menuFocus.ShowFocusHighlight && snap.Bind.ListScroll.VisibleCount > 0)
            data.ActivateRow(snap.Bind.ListScroll.SelectedSlot);

        return moved;
    }

    private static bool PollModalControls(
        ModernShopData data,
        AppModernControls modernControls,
        RootKeyboard keyboard,
        in ShopRenderModel model,
        ref ModernShopSnap snap)
    {
        var changed = false;

        if (model.Overlay == ShopOverlayKind.NumericInput)
        {
            if (snap.Bind.Shop != null)
            {
                var buf = snap.Bind.Shop.Runtime.Data.InputBuffer;
                var beforeLen = buf.Length;
                ShopInputHelper.PollNumericDigits(keyboard, buf, snap.Bind.Shop.Runtime.Submodals.Numeric.MaxDigits);
                changed = buf.Length != beforeLen || keyboard.Text.Count > 0;
            }

            if (modernControls.MenuAdjust.DigitalStep is var numAdj and not 0)
                data.StepOffer(numAdj);
            else if (modernControls.MenuTabPrev.WasPressed)
                data.StepOffer(-10);
            else if (modernControls.MenuTabNext.WasPressed)
                data.StepOffer(10);
        }

        var btnCount = 1 + (snap.Modal.ModalSecondaryLabel.Length > 0 ? 1 : 0) + (snap.Modal.ModalThirdLabel.Length > 0 ? 1 : 0);

        if (btnCount > 1 && modernControls.MenuNavigate.DigitalStep.X is var navX and not 0)
            snap.Modal.SelectedModalButton = (snap.Modal.SelectedModalButton + navX + btnCount) % btnCount;

        if (modernControls.MenuConfirm.WasPressed)
            data.ResolveModal(snap.Modal.SelectedModalButton);
        else if (modernControls.MenuCancel.WasPressed)
            data.ResolveModal(1);

        return changed;
    }

    private static void PollHaggleControls(
        ModernShopData data,
        AppModernControls modernControls,
        RootKeyboard keyboard,
        ref ModernShopSnap snap)
    {
        if (snap.Haggle.HaggleCanCounter)
            PollHaggleDigitTyping(keyboard, ref snap);

        var step = modernControls.MenuAdjust.DigitalStep != 0
            ? modernControls.MenuAdjust.DigitalStep
            : modernControls.MenuNavigate.DigitalStep.X;

        if (step != 0) data.StepOffer(step);
        if (modernControls.MenuConfirm.WasPressed) data.AcceptHagglePrice();
        else if (snap.Haggle.HaggleCanCounter && modernControls.MenuSecondary.WasPressed) data.SubmitHaggleOffer();
        else if (modernControls.MenuCancel.WasPressed) data.RefuseHaggle();
    }

    private static void PollHaggleDigitTyping(RootKeyboard keyboard, ref ModernShopSnap snap)
    {
        if (keyboard.IsKeyPressedRepeated(Keys.Backspace))
        {
            snap.Haggle.HaggleOffer = snap.Haggle.HaggleTypedActive ? snap.Haggle.HaggleOffer / 10u : 0u;
            snap.Haggle.HaggleTypedActive = true;
            snap.Haggle.HaggleOfferText = $"{Math.Max(1u, snap.Haggle.HaggleOffer):N0} GP";
            return;
        }

        for (var i = 0; i < keyboard.Text.Count; i++)
        {
            var v = keyboard.Text[i].Value;

            if (v is < '0' or > '9')
                continue;

            var digit = (uint)(v - '0');
            var cur = snap.Haggle.HaggleTypedActive ? snap.Haggle.HaggleOffer : 0u;
            snap.Haggle.HaggleOffer = Math.Clamp(cur * 10u + digit, 0u, 999999u);
            snap.Haggle.HaggleTypedActive = true;
            snap.Haggle.HaggleOfferText = $"{Math.Max(1u, snap.Haggle.HaggleOffer):N0} GP";
        }
    }
}
