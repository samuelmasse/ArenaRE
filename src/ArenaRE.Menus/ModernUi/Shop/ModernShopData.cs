namespace ArenaRE;

/// <summary>
/// Live data model and KBM/Controller input controller for Modern Shops, Taverns, Mages Guilds,
/// Temples, and Palaces — including interactive +/- and LT/RT haggle offer stepping.
/// </summary>
[App]
public class ModernShopData(
    AppWorldLifecycle lifecycle,
    AppModernControls modernControls,
    RootUiCursor uiCursor)
{
    /// <summary>Maximum visible service/stock list rows in the left dark-indigo marble slab.</summary>
    public const int MaxVisibleRows = 9;

    private readonly string[] rowLabels = new string[MaxVisibleRows];
    private ModernShopSnap snap = ModernShopSnap.CreateEmpty();

    /// <summary>Gets whether a gamepad is currently active.</summary>
    public bool IsGamepadActive => snap.IsGamepadActive;
    /// <summary>Gets the active shop overlay mode.</summary>
    public ShopOverlayKind Overlay => snap.Overlay;
    /// <summary>Gets the hammered-gold signboard title (e.g. "THE IRON ANVIL").</summary>
    public string SignboardTitle => snap.SignboardTitle;
    /// <summary>Gets the player's formatted gold purse readout.</summary>
    public string GoldText => snap.GoldText;
    /// <summary>Gets the left panel heading (service menu title or active stock list heading).</summary>
    public string LeftHeading => snap.LeftHeading;
    /// <summary>Gets the merchant's current quote or greeting text.</summary>
    public string DialogueText => snap.DialogueText;
    /// <summary>Gets the count of visible rows in the left marble slab.</summary>
    public int VisibleRowCount => snap.VisibleRowCount;
    /// <summary>Gets the highlighted visible row slot (0..MaxVisibleRows-1).</summary>
    public int SelectedSlot => snap.SelectedSlot;
    /// <summary>Gets the haggle item title.</summary>
    public string HaggleTitle => snap.HaggleTitle;
    /// <summary>Gets the merchant asking/offered price display string.</summary>
    public string HaggleAskText => snap.HaggleAskText;
    /// <summary>Gets the player's current counter-offer display string.</summary>
    public string HaggleOfferText => snap.HaggleOfferText;
    /// <summary>Gets whether counter-offering is permitted for the active haggle session.</summary>
    public bool HaggleCanCounter => snap.HaggleCanCounter;
    /// <summary>Gets the active Guild Spell Preview title and stats summary.</summary>
    public string SpellPreviewTitle => snap.SpellPreviewTitle;
    /// <summary>Gets the active Guild Spell Preview metadata and effect lines.</summary>
    public string SpellPreviewBody => snap.SpellPreviewBody;
    /// <summary>Gets whether a Yes/No, Numeric, or MessageBox modal overlay is visible.</summary>
    public bool HasModal => snap.HasModal;
    /// <summary>Gets the active modal heading.</summary>
    public string ModalTitle => snap.ModalTitle;
    /// <summary>Gets the active modal body text.</summary>
    public string ModalBody => snap.ModalBody;
    /// <summary>Gets the primary modal button label.</summary>
    public string ModalPrimaryLabel => snap.ModalPrimaryLabel;
    /// <summary>Gets the secondary modal button label (empty if single-button notice).</summary>
    public string ModalSecondaryLabel => snap.ModalSecondaryLabel;
    /// <summary>Gets the optional third modal button label (empty if unused).</summary>
    public string ModalThirdLabel => snap.ModalThirdLabel;

    /// <summary>Gets the display label for visible left-panel slot <paramref name="slot"/>.</summary>
    public string GetRowLabel(int slot) => (uint)slot < (uint)rowLabels.Length ? rowLabels[slot] ?? string.Empty : string.Empty;

    /// <summary>Refreshes shop render model, gold, haggle offer state, and polls Modern controls.</summary>
    public void Update(ShopServiceState shop)
    {
        snap.Shop = shop;
        snap.IsGamepadActive = modernControls.Actions.Devices.ActiveDevice == InputDeviceKind.Gamepad || uiCursor.IsHiddenByGamepad;
        var session = lifecycle.ActiveWorld?.Get<WorldSession>();
        snap.GoldText = session != null ? $"{session.Player.Status.Gold:N0} GP" : "0 GP";

        var model = shop.BuildModernRenderModel();
        snap.Overlay = model.Overlay;
        snap.SignboardTitle = Strip(model.Chrome.Title);
        snap.DialogueText = Strip(model.Chrome.Dialogue);

        if (model.Overlay != snap.LastOverlay || model.Chrome.MenuTitle != snap.LastMenuTitle)
        {
            snap.LastOverlay = model.Overlay;
            snap.LastMenuTitle = model.Chrome.MenuTitle;
            snap.ScrollOffset = 0;
            snap.SelectedSlot = 0;
        }

        PopulateLeftRows(in model);
        PopulateRightDetails(in model);
        PopulateModal(in model);

        if (shop.IsTransitioning)
            return;

        PollControls(shop, in model);
    }

    /// <summary>Activates visible left-panel slot <paramref name="slot"/>.</summary>
    public void ActivateRow(int slot)
    {
        if (snap.Shop == null || (uint)slot >= (uint)snap.VisibleRowCount)
            return;

        snap.SelectedSlot = slot;
        var idx = snap.ScrollOffset + slot;

        if (snap.Overlay == ShopOverlayKind.List)
            snap.Shop.ModernSelectListItem(idx);
        else if (snap.Overlay == ShopOverlayKind.None)
            snap.Shop.ModernSelectMenuOption(idx);
    }

    /// <summary>Steps back from the current list/submenu or leaves the building.</summary>
    public void BackOrLeave()
    {
        if (snap.Shop == null)
            return;

        if (snap.Overlay == ShopOverlayKind.List)
            snap.Shop.ModernCloseList();
        else if (snap.Overlay == ShopOverlayKind.Haggle)
            snap.Shop.ModernHaggleWalkAway();
        else if (snap.Overlay == ShopOverlayKind.SpellPreview)
            snap.Shop.ModernResolveSpellPreview(buy: false);
        else snap.Shop.ModernBackFromMenu();
    }

    /// <summary>Steps the haggle counter-offer gold or numeric input amount up or down.</summary>
    public void StepOffer(int direction)
    {
        if (snap.Overlay == ShopOverlayKind.NumericInput && snap.Shop != null)
        {
            var cur = HaggleRules.ParseDosDecimal(snap.Shop.Runtime.Data.InputBuffer.ToString());
            var next = (uint)Math.Max(1, (long)cur + direction);
            snap.Shop.Runtime.Data.InputBuffer.Clear();
            snap.Shop.Runtime.Data.InputBuffer.Append(next.ToString(CultureInfo.InvariantCulture));
            return;
        }

        var step = Math.Max(1u, snap.HaggleAskPrice / 20u);
        var updated = direction > 0 ? snap.HaggleOffer + step : (snap.HaggleOffer > step ? snap.HaggleOffer - step : 1u);
        snap.HaggleOffer = Math.Clamp(updated, 1u, 999999u);
        snap.HaggleOfferText = $"{snap.HaggleOffer:N0} GP";
    }

    /// <summary>Submits the active haggle counter-offer amount.</summary>
    public void SubmitHaggleOffer() => snap.Shop?.ModernHaggleOffer(snap.HaggleOffer);
    /// <summary>Accepts the merchant's current asking/offered price.</summary>
    public void AcceptHagglePrice() => snap.Shop?.ModernHaggleAccept();
    /// <summary>Walks away from the active haggle session.</summary>
    public void RefuseHaggle() => snap.Shop?.ModernHaggleWalkAway();
    /// <summary>Buys or backs out of the Mages Guild Spell Preview.</summary>
    public void ResolveSpellPreview(bool buy) => snap.Shop?.ModernResolveSpellPreview(buy);

    /// <summary>Commits modal choice 0 (Yes/Confirm/Continue), 1 (No/Cancel), or 2 (Optional third).</summary>
    public void ResolveModal(int choice)
    {
        if (snap.Shop == null)
            return;

        switch (snap.Overlay)
        {
            case ShopOverlayKind.YesNo:
                snap.Shop.ModernCommitYesNo(choice);
                break;
            case ShopOverlayKind.NumericInput:
                snap.Shop.ModernResolveNumeric(choice == 0);
                break;
            case ShopOverlayKind.MessageBox:
                snap.Shop.ModernDismissMessageBox();
                break;
        }
    }

    /// <summary>Clears cached shop state on unmount.</summary>
    public void Reset()
    {
        snap.Shop = null;
        snap.ScrollOffset = 0;
        snap.SelectedSlot = 0;
        snap.LastHaggleAsk = uint.MaxValue;
    }

    private void PopulateLeftRows(in ShopRenderModel model)
    {
        var isList = model.Overlay == ShopOverlayKind.List;
        var source = isList ? model.Payloads.List.Items : model.Chrome.MenuOptions;
        snap.LeftHeading = Strip(isList ? (model.Payloads.List.Title ?? "SELECT ITEM") : model.Chrome.MenuTitle).ToUpperInvariant();

        if (source == null || source.Count == 0)
        {
            snap.VisibleRowCount = 0;
            snap.SelectedSlot = 0;
            return;
        }

        snap.ScrollOffset = Math.Clamp(snap.ScrollOffset, 0, Math.Max(0, source.Count - MaxVisibleRows));
        var count = Math.Min(MaxVisibleRows, Math.Max(0, source.Count - snap.ScrollOffset));

        for (var i = 0; i < count; i++)
            rowLabels[i] = Strip(source[snap.ScrollOffset + i]);

        snap.VisibleRowCount = count;
        snap.SelectedSlot = Math.Clamp(snap.SelectedSlot, 0, Math.Max(0, count - 1));
    }

    private void PopulateRightDetails(in ShopRenderModel model)
    {
        if (model.Overlay == ShopOverlayKind.Haggle && model.Payloads.Haggle is { } hag)
        {
            snap.DialogueText = Strip(hag.Dialogue);
            snap.HaggleTitle = Strip(hag.Header.Title);
            snap.HaggleCanCounter = hag.CanCounterOffer;
            snap.HaggleAskPrice = hag.Header.CurrentPrice;
            snap.HaggleAskText = $"{hag.Header.CurrentPrice:N0} GP";

            if (snap.LastHaggleAsk != hag.Header.CurrentPrice)
            {
                snap.LastHaggleAsk = hag.Header.CurrentPrice;
                snap.HaggleOffer = hag.Header.CurrentPrice;
            }

            snap.HaggleOfferText = $"{snap.HaggleOffer:N0} GP";
        }
        else snap.LastHaggleAsk = uint.MaxValue;

        if (model.Overlay == ShopOverlayKind.SpellPreview && model.Payloads.SpellPreview is { } sp)
        {
            snap.SpellPreviewTitle = sp.SpellName.ToUpperInvariant();
            var desc = sp.DescriptionLines.Count > 0 ? string.Join('\n', sp.DescriptionLines) : string.Empty;
            snap.SpellPreviewBody = $"Element: {sp.ElementName}   Target: {sp.TargetName}\n"
                + $"Cast Cost: {sp.CastingSpCost} SP   Guild Price: {sp.GoldPrice:N0} GP\n\n{desc}";
        }
    }

    private void PopulateModal(in ShopRenderModel model)
    {
        snap.HasModal = true;
        snap.ModalThirdLabel = string.Empty;

        switch (model.Overlay)
        {
            case ShopOverlayKind.YesNo when model.Payloads.YesNo is { } yn:
                snap.ModalTitle = Strip(yn.Title).ToUpperInvariant();
                snap.ModalBody = Strip(yn.Body);
                snap.ModalPrimaryLabel = Strip(yn.YesLabel);
                snap.ModalSecondaryLabel = Strip(yn.NoLabel);
                snap.ModalThirdLabel = yn.ThirdLabel != null ? Strip(yn.ThirdLabel) : string.Empty;
                break;
            case ShopOverlayKind.NumericInput when model.Payloads.NumericInput is { } num:
                snap.ModalTitle = Strip(num.Title).ToUpperInvariant();
                snap.ModalBody = $"{Strip(num.Prompt)}\n\nAmount:  {(num.InputText.Length > 0 ? num.InputText : "1")}_";
                snap.ModalPrimaryLabel = "CONFIRM [Enter]";
                snap.ModalSecondaryLabel = "CANCEL [Esc]";
                break;
            case ShopOverlayKind.MessageBox:
                snap.ModalTitle = snap.SignboardTitle;
                snap.ModalBody = Strip(model.Payloads.MessageBoxText ?? string.Empty);
                snap.ModalPrimaryLabel = "CONTINUE [Enter]";
                snap.ModalSecondaryLabel = string.Empty;
                break;
            default:
                snap.HasModal = false;
                break;
        }
    }

    private void PollControls(ShopServiceState shop, in ShopRenderModel model)
    {
        if (snap.HasModal)
        {
            if (model.Overlay == ShopOverlayKind.NumericInput)
            {
                var adj = modernControls.MenuAdjust.DigitalStep;

                if (adj != 0)
                    StepOffer(adj);
            }

            if (modernControls.MenuConfirm.WasPressed)
                ResolveModal(0);
            else if (modernControls.MenuCancel.WasPressed)
                ResolveModal(1);

            return;
        }

        if (model.Overlay == ShopOverlayKind.Haggle)
        {
            var adj = modernControls.MenuAdjust.DigitalStep;
            var navX = modernControls.MenuNavigate.DigitalStep.X;

            if (adj != 0)
                StepOffer(adj);
            else if (navX != 0)
                StepOffer(navX);

            if (modernControls.MenuConfirm.WasPressed)
                AcceptHagglePrice();
            else if (snap.HaggleCanCounter && modernControls.MenuSecondary.WasPressed)
                SubmitHaggleOffer();
            else if (modernControls.MenuCancel.WasPressed)
                RefuseHaggle();

            return;
        }

        if (model.Overlay == ShopOverlayKind.SpellPreview)
        {
            if (modernControls.MenuConfirm.WasPressed)
                ResolveSpellPreview(true);
            else if (modernControls.MenuCancel.WasPressed)
                ResolveSpellPreview(false);

            return;
        }

        if (modernControls.MenuCancel.WasPressed)
        {
            BackOrLeave();
            return;
        }

        var navY = modernControls.MenuNavigate.DigitalStep.Y;

        if (navY != 0 && snap.VisibleRowCount > 0)
            StepList(navY);

        if (modernControls.MenuConfirm.WasPressed && snap.VisibleRowCount > 0)
            ActivateRow(snap.SelectedSlot);
    }

    private void StepList(int deltaY)
    {
        var next = snap.SelectedSlot + deltaY;

        if (next < 0)
        {
            snap.ScrollOffset = Math.Max(0, snap.ScrollOffset - 1);
            snap.SelectedSlot = 0;
        }
        else if (next >= snap.VisibleRowCount)
        {
            snap.ScrollOffset++;
            snap.SelectedSlot = Math.Max(0, snap.VisibleRowCount - 1);
        }
        else snap.SelectedSlot = next;
    }

    private static string Strip(string? raw) => string.IsNullOrEmpty(raw) ? string.Empty : ShopContextSeedRules.StripColorCodes(raw);
}
