namespace ArenaRE;

/// <summary>
/// Live data model and KBM/Controller input controller for Modern Shops, Taverns, Mages Guilds,
/// Temples, and Palaces — parsing multi-column stock tables and interactive haggle stepping.
/// </summary>
[App]
public class ModernShopData(
    AppWorldLifecycle lifecycle,
    AppModernControls modernControls,
    RootKeyboard keyboard,
    ModernMenuFocus menuFocus)
{
    /// <summary>Maximum visible service or catalog rows per page.</summary>
    public const int MaxVisibleRows = 9;

    private readonly ModernShopRow[] rows = new ModernShopRow[MaxVisibleRows];
    private ModernShopSnap snap = ModernShopSnap.CreateEmpty();

    /// <summary>Gets whether a gamepad is currently active.</summary>
    public bool IsGamepadActive => snap.Bind.IsGamepadActive;
    /// <summary>Gets the active shop overlay mode.</summary>
    public ShopOverlayKind Overlay => snap.Bind.Overlay;
    /// <summary>Gets the hammered-gold signboard title (e.g. "THE IRON ANVIL").</summary>
    public string SignboardTitle => snap.Chrome.SignboardTitle;
    /// <summary>Gets the player's formatted gold purse readout.</summary>
    public string GoldText => snap.Chrome.GoldText;
    /// <summary>Gets the active service menu or stock catalog heading.</summary>
    public string LeftHeading => snap.Chrome.LeftHeading;
    /// <summary>Gets the column 2 header (e.g. HANDS or SLOT).</summary>
    public string Spec1Header => snap.Chrome.Spec1Header;
    /// <summary>Gets the column 3 header (e.g. WEIGHT).</summary>
    public string Spec2Header => snap.Chrome.Spec2Header;
    /// <summary>Gets the rightmost price column header.</summary>
    public string PriceHeader => snap.Chrome.PriceHeader;
    /// <summary>Gets the page scroll summary (e.g. "1-9 of 18").</summary>
    public string ScrollLabel => snap.Chrome.ScrollLabel;
    /// <summary>Gets whether the active list uses multi-column headers.</summary>
    public bool HasTableColumns => snap.Spell.HasTableColumns;
    /// <summary>Gets the live scroll state for the active shop list.</summary>
    public ModernListScroll ListScroll => snap.Bind.ListScroll;
    /// <summary>Gets whether the catalog has more items than fit on one page.</summary>
    public bool CanScroll => snap.Bind.ListScroll.CanScroll;
    /// <summary>Gets the merchant's current quote or greeting text.</summary>
    public string DialogueText => snap.Chrome.DialogueText;
    /// <summary>Gets the count of visible rows in the active service or catalog list.</summary>
    public int VisibleRowCount => snap.Bind.ListScroll.VisibleCount;
    /// <summary>Gets the highlighted visible row slot (0..MaxVisibleRows-1).</summary>
    public int SelectedSlot => snap.Bind.ListScroll.SelectedSlot;
    /// <summary>Gets the highlighted modal button index (0..2).</summary>
    public int SelectedModalButton => snap.Modal.SelectedModalButton;
    /// <summary>Gets the haggle item title.</summary>
    public string HaggleTitle => snap.Haggle.HaggleTitle;
    /// <summary>Gets the merchant asking/offered price display string.</summary>
    public string HaggleAskText => snap.Haggle.HaggleAskText;
    /// <summary>Gets the player's current counter-offer display string.</summary>
    public string HaggleOfferText => snap.Haggle.HaggleOfferText;
    /// <summary>Gets whether counter-offering is permitted for the active haggle session.</summary>
    public bool HaggleCanCounter => snap.Haggle.HaggleCanCounter;
    /// <summary>Gets the active Guild Spell Preview title.</summary>
    public string SpellPreviewTitle => snap.Spell.SpellPreviewTitle;
    /// <summary>Gets the active Guild Spell Preview metadata and effect lines.</summary>
    public string SpellPreviewBody => snap.Spell.SpellPreviewBody;
    /// <summary>Gets whether a Yes/No, Numeric, or MessageBox modal overlay is visible.</summary>
    public bool HasModal => snap.Modal.HasModal;
    /// <summary>Gets the active modal heading.</summary>
    public string ModalTitle => snap.Modal.ModalTitle;
    /// <summary>Gets the active modal body text.</summary>
    public string ModalBody => snap.Modal.ModalBody;
    /// <summary>Gets the primary modal button label.</summary>
    public string ModalPrimaryLabel => snap.Modal.ModalPrimaryLabel;
    /// <summary>Gets the secondary modal button label.</summary>
    public string ModalSecondaryLabel => snap.Modal.ModalSecondaryLabel;
    /// <summary>Gets the optional third modal button label.</summary>
    public string ModalThirdLabel => snap.Modal.ModalThirdLabel;

    /// <summary>Gets the parsed multi-column row for visible slot <paramref name="slot"/>.</summary>
    public ModernShopRow GetRow(int slot) => (uint)slot < (uint)rows.Length ? rows[slot] : default;

    /// <summary>Refreshes shop render model, parsed rows, gold, haggle state, and polls Modern controls.</summary>
    public void Update(ShopServiceState shop) => Update(shop, true);

    /// <summary>Refreshes shop render model, parsed rows, gold, haggle state, and optionally polls Modern controls.</summary>
    public void Update(ShopServiceState shop, bool pollInput)
    {
        snap.Bind.Shop = shop;
        snap.Bind.IsGamepadActive = menuFocus.IsGamepadActive;
        var session = lifecycle.ActiveWorld?.Get<WorldSession>();
        snap.Chrome.GoldText = session != null ? $"{session.Player.Status.Gold:N0} GP" : "0 GP";

        var model = shop.BuildModernRenderModel();
        snap.Bind.Overlay = model.Overlay;
        snap.Chrome.SignboardTitle = ModernShopRowParser.CleanText(model.Chrome.Title);
        snap.Chrome.DialogueText = ModernShopRowParser.CleanText(model.Chrome.Dialogue);

        if (model.Overlay != snap.Bind.LastOverlay || model.Chrome.MenuTitle != snap.Bind.LastMenuTitle)
        {
            snap.Bind.LastOverlay = model.Overlay;
            snap.Bind.LastMenuTitle = model.Chrome.MenuTitle;
            snap.Bind.ListScroll.Reset(MaxVisibleRows);
            snap.Modal.SelectedModalButton = 0;
            snap.Haggle.HaggleTypedActive = false;
        }

        PopulateRows(in model);
        PopulateRightDetails(in model);
        PopulateModal(in model);

        var canPoll = pollInput && !shop.IsTransitioning;

        if (canPoll && ModernShopInputHelper.PollControls(this, modernControls, keyboard, menuFocus, in model, ref snap))
        {
            var refreshed = shop.BuildModernRenderModel();
            PopulateRows(in refreshed);
            PopulateModal(in refreshed);
        }
    }

    /// <summary>Activates visible slot <paramref name="slot"/>.</summary>
    public void ActivateRow(int slot)
    {
        if (snap.Bind.Shop == null || (uint)slot >= (uint)snap.Bind.ListScroll.VisibleCount)
            return;

        snap.Bind.ListScroll.SelectedSlot = slot;
        var idx = snap.Bind.ListScroll.ScrollOffset + slot;

        if (snap.Bind.Overlay == ShopOverlayKind.List)
            snap.Bind.Shop.ModernSelectListItem(idx);
        else if (snap.Bind.Overlay == ShopOverlayKind.None)
            snap.Bind.Shop.ModernSelectMenuOption(idx);
    }

    /// <summary>Scrolls the catalog list by <paramref name="delta"/> rows.</summary>
    public void ScrollRows(int delta)
    {
        if (snap.Bind.ListScroll.ScrollBy(delta) && snap.Bind.Shop != null)
            PopulateRows(snap.Bind.Shop.BuildModernRenderModel());
    }

    /// <summary>Applies mouse wheel scrolling to the catalog list.</summary>
    public void ScrollWheel(float wheelY)
    {
        if (snap.Bind.ListScroll.ScrollByWheel(wheelY) && snap.Bind.Shop != null)
            PopulateRows(snap.Bind.Shop.BuildModernRenderModel());
    }

    /// <summary>Sets catalog scroll offset from a normalized scrollbar track fraction.</summary>
    public void SetScrollFraction(float fraction)
    {
        if (snap.Bind.ListScroll.SetFraction(fraction) && snap.Bind.Shop != null)
            PopulateRows(snap.Bind.Shop.BuildModernRenderModel());
    }

    /// <summary>Steps back from the current list/submenu or leaves the building.</summary>
    public void BackOrLeave()
    {
        if (snap.Bind.Shop == null)
            return;

        if (snap.Bind.Overlay == ShopOverlayKind.List)
            snap.Bind.Shop.ModernCloseList();
        else if (snap.Bind.Overlay == ShopOverlayKind.Haggle)
            snap.Bind.Shop.ModernHaggleWalkAway();
        else if (snap.Bind.Overlay == ShopOverlayKind.SpellPreview)
            snap.Bind.Shop.ModernResolveSpellPreview(buy: false);
        else snap.Bind.Shop.ModernBackFromMenu();
    }

    /// <summary>Steps the haggle counter-offer gold or numeric input amount up or down.</summary>
    public void StepOffer(int direction)
    {
        if (snap.Bind.Overlay == ShopOverlayKind.NumericInput && snap.Bind.Shop != null)
        {
            var buf = snap.Bind.Shop.Runtime.Data.InputBuffer;
            var cur = buf.Length > 0 ? HaggleRules.ParseDosDecimal(buf.ToString()) : 1u;
            var maxVal = ModernShopInputHelper.ComputeMaxNumericValue(snap.Bind.Shop.Runtime.Submodals.Numeric.MaxDigits);
            var next = (uint)Math.Clamp((long)cur + direction, 1L, maxVal);
            buf.Clear();
            buf.Append(next.ToString(CultureInfo.InvariantCulture));
            PopulateModal(snap.Bind.Shop.BuildModernRenderModel());
            return;
        }

        snap.Haggle.HaggleTypedActive = false;
        var step = Math.Max(1u, snap.Haggle.HaggleAskPrice / 20u);
        var magnitude = (uint)Math.Max(1, Math.Abs(direction));
        var delta = step * magnitude;
        var offer = snap.Haggle.HaggleOffer;
        var updated = direction > 0 ? offer + delta : (offer > delta ? offer - delta : 1u);
        snap.Haggle.HaggleOffer = Math.Clamp(updated, 1u, 999999u);
        snap.Haggle.HaggleOfferText = $"{snap.Haggle.HaggleOffer:N0} GP";
    }

    /// <summary>Submits the active haggle counter-offer amount.</summary>
    public void SubmitHaggleOffer() => snap.Bind.Shop?.ModernHaggleOffer(snap.Haggle.HaggleOffer);
    /// <summary>Accepts the merchant's current asking/offered price.</summary>
    public void AcceptHagglePrice() => snap.Bind.Shop?.ModernHaggleAccept();
    /// <summary>Walks away from the active haggle session.</summary>
    public void RefuseHaggle() => snap.Bind.Shop?.ModernHaggleWalkAway();
    /// <summary>Buys or backs out of the Mages Guild Spell Preview.</summary>
    public void ResolveSpellPreview(bool buy) => snap.Bind.Shop?.ModernResolveSpellPreview(buy);

    /// <summary>Commits modal choice 0 (Yes/Confirm/Continue), 1 (No/Cancel), or 2 (Optional third).</summary>
    public void ResolveModal(int choice)
    {
        if (snap.Bind.Shop == null)
            return;

        switch (snap.Bind.Overlay)
        {
            case ShopOverlayKind.YesNo: snap.Bind.Shop.ModernCommitYesNo(choice); break;
            case ShopOverlayKind.NumericInput: snap.Bind.Shop.ModernResolveNumeric(choice == 0); break;
            case ShopOverlayKind.MessageBox:
            case ShopOverlayKind.StripMessage:
                snap.Bind.Shop.ModernDismissMessageBox();
                break;
        }
    }

    /// <summary>Clears cached shop state on unmount.</summary>
    public void Reset()
    {
        snap.Bind.Shop = null;
        snap.Bind.ListScroll.Reset(MaxVisibleRows);
        snap.Modal.SelectedModalButton = 0;
        snap.Haggle.HaggleTypedActive = false;
        snap.Haggle.LastHaggleAsk = uint.MaxValue;
    }

    private void PopulateRows(in ShopRenderModel model)
    {
        var isList = model.Overlay == ShopOverlayKind.List;
        var kind = isList ? model.Payloads.List.Kind : ArenaListKind.NewPopList;
        var source = isList ? model.Payloads.List.Items : model.Chrome.MenuOptions;
        var rawTitle = isList ? model.Payloads.List.Title : model.Chrome.MenuTitle;
        var cleanTitle = ModernShopRowParser.CleanText(rawTitle);
        snap.Chrome.LeftHeading = (cleanTitle.Length > 0 ? cleanTitle : "WARES & SERVICES").ToUpperInvariant();

        var (isTable, h1, h2, hp) = isList ? ModernShopRowParser.GetColumnHeaders(kind) : (false, string.Empty, string.Empty, string.Empty);
        snap.Spell.HasTableColumns = isTable;
        snap.Chrome.Spec1Header = h1;
        snap.Chrome.Spec2Header = h2;
        snap.Chrome.PriceHeader = hp;

        if (source == null || source.Count == 0)
        {
            snap.Bind.ListScroll.SyncTotal(0, MaxVisibleRows);
            snap.Chrome.ScrollLabel = string.Empty;
            return;
        }

        snap.Bind.ListScroll.SyncTotal(source.Count, MaxVisibleRows);
        var anyPrice = false;

        for (var i = 0; i < snap.Bind.ListScroll.VisibleCount; i++)
        {
            rows[i] = ModernShopRowParser.Parse(source[snap.Bind.ListScroll.ScrollOffset + i], kind, isList);
            anyPrice |= rows[i].Price.Length > 0;
        }

        if (!anyPrice && h1.Length == 0 && h2.Length == 0)
            snap.Chrome.PriceHeader = string.Empty;

        snap.Chrome.ScrollLabel = snap.Bind.ListScroll.CanScroll
            ? $"Showing {snap.Bind.ListScroll.FormatRange()}"
            : $"{source.Count} items";
    }

    private void PopulateRightDetails(in ShopRenderModel model)
    {
        if (model.Overlay == ShopOverlayKind.Haggle && model.Payloads.Haggle is { } hag)
        {
            snap.Chrome.DialogueText = ModernShopRowParser.CleanText(hag.Dialogue);
            snap.Haggle.HaggleTitle = ModernShopRowParser.CleanText(hag.Header.Title);
            snap.Haggle.HaggleCanCounter = hag.CanCounterOffer;
            snap.Haggle.HaggleAskPrice = hag.Header.CurrentPrice;
            snap.Haggle.HaggleAskText = $"{hag.Header.CurrentPrice:N0} GP";

            if (snap.Haggle.LastHaggleAsk != hag.Header.CurrentPrice)
            {
                snap.Haggle.LastHaggleAsk = hag.Header.CurrentPrice;
                snap.Haggle.HaggleOffer = hag.Header.CurrentPrice;
                snap.Haggle.HaggleTypedActive = false;
            }

            snap.Haggle.HaggleOfferText = $"{snap.Haggle.HaggleOffer:N0} GP";
        }
        else snap.Haggle.LastHaggleAsk = uint.MaxValue;

        if (model.Overlay == ShopOverlayKind.SpellPreview && model.Payloads.SpellPreview is { } sp)
        {
            snap.Spell.SpellPreviewTitle = sp.SpellName;
            var desc = sp.DescriptionLines.Count > 0 ? string.Join('\n', sp.DescriptionLines) : string.Empty;
            snap.Spell.SpellPreviewBody = $"Element: {sp.ElementName}   |   Target: {sp.TargetName}\n"
                + $"Cast Cost: {sp.CastingSpCost} SP   |   Guild Price: {sp.GoldPrice:N0} GP\n\n{desc}";
        }
    }

    private void PopulateModal(in ShopRenderModel model)
    {
        snap.Modal.HasModal = true;
        snap.Modal.ModalThirdLabel = string.Empty;

        switch (model.Overlay)
        {
            case ShopOverlayKind.YesNo when model.Payloads.YesNo is { } yn:
                snap.Modal.ModalTitle = ModernShopRowParser.CleanText(yn.Title).ToUpperInvariant();
                snap.Modal.ModalBody = ModernShopRowParser.CleanText(yn.Body);
                snap.Modal.ModalPrimaryLabel = ModernShopRowParser.CleanText(yn.YesLabel);
                snap.Modal.ModalSecondaryLabel = ModernShopRowParser.CleanText(yn.NoLabel);
                snap.Modal.ModalThirdLabel = yn.ThirdLabel != null ? ModernShopRowParser.CleanText(yn.ThirdLabel) : string.Empty;
                break;
            case ShopOverlayKind.NumericInput when model.Payloads.NumericInput is { } num:
                var numTitle = ModernShopRowParser.CleanText(num.Title);
                snap.Modal.ModalTitle = (numTitle.Length > 0 ? numTitle : snap.Chrome.SignboardTitle).ToUpperInvariant();
                var entered = num.InputText.Length > 0 ? num.InputText : "1";
                snap.Modal.ModalBody = $"{ModernShopRowParser.CleanText(num.Prompt)}\n\nAmount:  {entered}_";
                snap.Modal.ModalPrimaryLabel = snap.Bind.IsGamepadActive ? "CONFIRM (A)" : "CONFIRM [Enter]";
                snap.Modal.ModalSecondaryLabel = snap.Bind.IsGamepadActive ? "CANCEL (B)" : "CANCEL [Esc]";
                break;
            case ShopOverlayKind.MessageBox:
            case ShopOverlayKind.StripMessage:
                snap.Modal.ModalTitle = snap.Chrome.SignboardTitle;
                snap.Modal.ModalBody = ModernShopRowParser.CleanText(model.Payloads.MessageBox?.Text);
                snap.Modal.ModalPrimaryLabel = snap.Bind.IsGamepadActive ? "CONTINUE (A)" : "CONTINUE [Enter]";
                snap.Modal.ModalSecondaryLabel = string.Empty;
                break;
            default:
                snap.Modal.HasModal = false;
                break;
        }

        var maxBtn = snap.Modal.ModalThirdLabel.Length > 0 ? 2 : (snap.Modal.ModalSecondaryLabel.Length > 0 ? 1 : 0);
        snap.Modal.SelectedModalButton = Math.Clamp(snap.Modal.SelectedModalButton, 0, maxBtn);
    }
}
