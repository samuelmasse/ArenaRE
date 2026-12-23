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
    RootUiCursor uiCursor)
{
    /// <summary>Maximum visible service or catalog rows per page.</summary>
    public const int MaxVisibleRows = 9;

    private readonly ModernShopRow[] rows = new ModernShopRow[MaxVisibleRows];
    private ModernShopSnap snap = ModernShopSnap.CreateEmpty();

    /// <summary>Gets whether a gamepad is currently active.</summary>
    public bool IsGamepadActive => snap.IsGamepadActive;
    /// <summary>Gets the active shop overlay mode.</summary>
    public ShopOverlayKind Overlay => snap.Overlay;
    /// <summary>Gets the hammered-gold signboard title (e.g. "THE IRON ANVIL").</summary>
    public string SignboardTitle => snap.SignboardTitle;
    /// <summary>Gets the player's formatted gold purse readout.</summary>
    public string GoldText => snap.GoldText;
    /// <summary>Gets the active service menu or stock catalog heading.</summary>
    public string LeftHeading => snap.LeftHeading;
    /// <summary>Gets the column 2 header (e.g. HANDS or SLOT).</summary>
    public string Spec1Header => snap.Spec1Header;
    /// <summary>Gets the column 3 header (e.g. WEIGHT).</summary>
    public string Spec2Header => snap.Spec2Header;
    /// <summary>Gets the rightmost price column header.</summary>
    public string PriceHeader => snap.PriceHeader;
    /// <summary>Gets the page scroll summary (e.g. "1-9 of 18").</summary>
    public string ScrollLabel => snap.ScrollLabel;
    /// <summary>Gets whether the active list uses multi-column headers.</summary>
    public bool HasTableColumns => snap.HasTableColumns;
    /// <summary>Gets the live scroll state for the active shop list.</summary>
    public ModernListScroll ListScroll => snap.ListScroll;
    /// <summary>Gets whether the catalog has more items than fit on one page.</summary>
    public bool CanScroll => snap.ListScroll.CanScroll;
    /// <summary>Gets the merchant's current quote or greeting text.</summary>
    public string DialogueText => snap.DialogueText;
    /// <summary>Gets the count of visible rows in the active service or catalog list.</summary>
    public int VisibleRowCount => snap.ListScroll.VisibleCount;
    /// <summary>Gets the highlighted visible row slot (0..MaxVisibleRows-1).</summary>
    public int SelectedSlot => snap.ListScroll.SelectedSlot;
    /// <summary>Gets the highlighted modal button index (0..2).</summary>
    public int SelectedModalButton => snap.SelectedModalButton;
    /// <summary>Gets the haggle item title.</summary>
    public string HaggleTitle => snap.HaggleTitle;
    /// <summary>Gets the merchant asking/offered price display string.</summary>
    public string HaggleAskText => snap.HaggleAskText;
    /// <summary>Gets the player's current counter-offer display string.</summary>
    public string HaggleOfferText => snap.HaggleOfferText;
    /// <summary>Gets whether counter-offering is permitted for the active haggle session.</summary>
    public bool HaggleCanCounter => snap.HaggleCanCounter;
    /// <summary>Gets the active Guild Spell Preview title.</summary>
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
    /// <summary>Gets the secondary modal button label.</summary>
    public string ModalSecondaryLabel => snap.ModalSecondaryLabel;
    /// <summary>Gets the optional third modal button label.</summary>
    public string ModalThirdLabel => snap.ModalThirdLabel;

    /// <summary>Gets the parsed multi-column row for visible slot <paramref name="slot"/>.</summary>
    public ModernShopRow GetRow(int slot) => (uint)slot < (uint)rows.Length ? rows[slot] : default;

    /// <summary>Refreshes shop render model, parsed rows, gold, haggle state, and optionally polls Modern controls.</summary>
    public void Update(ShopServiceState shop, bool pollInput = true)
    {
        snap.Shop = shop;
        snap.IsGamepadActive = modernControls.Actions.Devices.ActiveDevice == InputDeviceKind.Gamepad || uiCursor.IsHiddenByGamepad;
        var session = lifecycle.ActiveWorld?.Get<WorldSession>();
        snap.GoldText = session != null ? $"{session.Player.Status.Gold:N0} GP" : "0 GP";

        var model = shop.BuildModernRenderModel();
        snap.Overlay = model.Overlay;
        snap.SignboardTitle = ModernShopRowParser.CleanText(model.Chrome.Title);
        snap.DialogueText = ModernShopRowParser.CleanText(model.Chrome.Dialogue);

        if (model.Overlay != snap.LastOverlay || model.Chrome.MenuTitle != snap.LastMenuTitle)
        {
            snap.LastOverlay = model.Overlay;
            snap.LastMenuTitle = model.Chrome.MenuTitle;
            snap.ListScroll.Reset(MaxVisibleRows);
            snap.SelectedModalButton = 0;
            snap.HaggleTypedActive = false;
        }

        PopulateRows(in model);
        PopulateRightDetails(in model);
        PopulateModal(in model);

        var canPoll = pollInput && !shop.IsTransitioning;

        if (canPoll && ModernShopInputHelper.PollControls(this, modernControls, keyboard, in model, ref snap))
        {
            var refreshed = shop.BuildModernRenderModel();
            PopulateRows(in refreshed);
            PopulateModal(in refreshed);
        }
    }

    /// <summary>Activates visible slot <paramref name="slot"/>.</summary>
    public void ActivateRow(int slot)
    {
        if (snap.Shop == null || (uint)slot >= (uint)snap.ListScroll.VisibleCount)
            return;

        snap.ListScroll.SelectedSlot = slot;
        var idx = snap.ListScroll.ScrollOffset + slot;

        if (snap.Overlay == ShopOverlayKind.List)
            snap.Shop.ModernSelectListItem(idx);
        else if (snap.Overlay == ShopOverlayKind.None)
            snap.Shop.ModernSelectMenuOption(idx);
    }

    /// <summary>Scrolls the catalog list by <paramref name="delta"/> rows.</summary>
    public void ScrollRows(int delta)
    {
        if (snap.ListScroll.ScrollBy(delta) && snap.Shop != null)
            PopulateRows(snap.Shop.BuildModernRenderModel());
    }

    /// <summary>Applies mouse wheel scrolling to the catalog list.</summary>
    public void ScrollWheel(float wheelY)
    {
        if (snap.ListScroll.ScrollByWheel(wheelY) && snap.Shop != null)
            PopulateRows(snap.Shop.BuildModernRenderModel());
    }

    /// <summary>Sets catalog scroll offset from a normalized scrollbar track fraction.</summary>
    public void SetScrollFraction(float fraction)
    {
        if (snap.ListScroll.SetFraction(fraction) && snap.Shop != null)
            PopulateRows(snap.Shop.BuildModernRenderModel());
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
            var buf = snap.Shop.Runtime.Data.InputBuffer;
            var cur = buf.Length > 0 ? HaggleRules.ParseDosDecimal(buf.ToString()) : 1u;
            var maxVal = ModernShopInputHelper.ComputeMaxNumericValue(snap.Shop.Runtime.Submodals.Numeric.MaxDigits);
            var next = (uint)Math.Clamp((long)cur + direction, 1L, maxVal);
            buf.Clear();
            buf.Append(next.ToString(CultureInfo.InvariantCulture));
            PopulateModal(snap.Shop.BuildModernRenderModel());
            return;
        }

        snap.HaggleTypedActive = false;
        var step = Math.Max(1u, snap.HaggleAskPrice / 20u);
        var magnitude = (uint)Math.Max(1, Math.Abs(direction));
        var delta = step * magnitude;
        var updated = direction > 0 ? snap.HaggleOffer + delta : (snap.HaggleOffer > delta ? snap.HaggleOffer - delta : 1u);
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
            case ShopOverlayKind.YesNo: snap.Shop.ModernCommitYesNo(choice); break;
            case ShopOverlayKind.NumericInput: snap.Shop.ModernResolveNumeric(choice == 0); break;
            case ShopOverlayKind.MessageBox:
            case ShopOverlayKind.StripMessage:
                snap.Shop.ModernDismissMessageBox();
                break;
        }
    }

    /// <summary>Clears cached shop state on unmount.</summary>
    public void Reset()
    {
        snap.Shop = null;
        snap.ListScroll.Reset(MaxVisibleRows);
        snap.SelectedModalButton = 0;
        snap.HaggleTypedActive = false;
        snap.LastHaggleAsk = uint.MaxValue;
    }

    private void PopulateRows(in ShopRenderModel model)
    {
        var isList = model.Overlay == ShopOverlayKind.List;
        var kind = isList ? model.Payloads.List.Kind : ArenaListKind.NewPopList;
        var source = isList ? model.Payloads.List.Items : model.Chrome.MenuOptions;
        var rawTitle = isList ? model.Payloads.List.Title : model.Chrome.MenuTitle;
        var cleanTitle = ModernShopRowParser.CleanText(rawTitle);
        snap.LeftHeading = (cleanTitle.Length > 0 ? cleanTitle : "WARES & SERVICES").ToUpperInvariant();

        var (isTable, h1, h2, hp) = isList ? ModernShopRowParser.GetColumnHeaders(kind) : (false, string.Empty, string.Empty, string.Empty);
        snap.HasTableColumns = isTable;
        snap.Spec1Header = h1;
        snap.Spec2Header = h2;
        snap.PriceHeader = hp;

        if (source == null || source.Count == 0)
        {
            snap.ListScroll.SyncTotal(0, MaxVisibleRows);
            snap.ScrollLabel = string.Empty;
            return;
        }

        snap.ListScroll.SyncTotal(source.Count, MaxVisibleRows);
        var anyPrice = false;

        for (var i = 0; i < snap.ListScroll.VisibleCount; i++)
        {
            rows[i] = ModernShopRowParser.Parse(source[snap.ListScroll.ScrollOffset + i], kind, isList);
            anyPrice |= rows[i].Price.Length > 0;
        }

        if (!anyPrice && h1.Length == 0 && h2.Length == 0)
            snap.PriceHeader = string.Empty;

        snap.ScrollLabel = snap.ListScroll.CanScroll
            ? $"Showing {snap.ListScroll.FormatRange()}"
            : $"{source.Count} items";
    }

    private void PopulateRightDetails(in ShopRenderModel model)
    {
        if (model.Overlay == ShopOverlayKind.Haggle && model.Payloads.Haggle is { } hag)
        {
            snap.DialogueText = ModernShopRowParser.CleanText(hag.Dialogue);
            snap.HaggleTitle = ModernShopRowParser.CleanText(hag.Header.Title);
            snap.HaggleCanCounter = hag.CanCounterOffer;
            snap.HaggleAskPrice = hag.Header.CurrentPrice;
            snap.HaggleAskText = $"{hag.Header.CurrentPrice:N0} GP";

            if (snap.LastHaggleAsk != hag.Header.CurrentPrice)
            {
                snap.LastHaggleAsk = hag.Header.CurrentPrice;
                snap.HaggleOffer = hag.Header.CurrentPrice;
                snap.HaggleTypedActive = false;
            }

            snap.HaggleOfferText = $"{snap.HaggleOffer:N0} GP";
        }
        else snap.LastHaggleAsk = uint.MaxValue;

        if (model.Overlay == ShopOverlayKind.SpellPreview && model.Payloads.SpellPreview is { } sp)
        {
            snap.SpellPreviewTitle = sp.SpellName;
            var desc = sp.DescriptionLines.Count > 0 ? string.Join('\n', sp.DescriptionLines) : string.Empty;
            snap.SpellPreviewBody = $"Element: {sp.ElementName}   |   Target: {sp.TargetName}\n"
                + $"Cast Cost: {sp.CastingSpCost} SP   |   Guild Price: {sp.GoldPrice:N0} GP\n\n{desc}";
        }
    }

    private void PopulateModal(in ShopRenderModel model)
    {
        snap.HasModal = true;
        snap.ModalThirdLabel = string.Empty;

        switch (model.Overlay)
        {
            case ShopOverlayKind.YesNo when model.Payloads.YesNo is { } yn:
                snap.ModalTitle = ModernShopRowParser.CleanText(yn.Title).ToUpperInvariant();
                snap.ModalBody = ModernShopRowParser.CleanText(yn.Body);
                snap.ModalPrimaryLabel = ModernShopRowParser.CleanText(yn.YesLabel);
                snap.ModalSecondaryLabel = ModernShopRowParser.CleanText(yn.NoLabel);
                snap.ModalThirdLabel = yn.ThirdLabel != null ? ModernShopRowParser.CleanText(yn.ThirdLabel) : string.Empty;
                break;
            case ShopOverlayKind.NumericInput when model.Payloads.NumericInput is { } num:
                var numTitle = ModernShopRowParser.CleanText(num.Title);
                snap.ModalTitle = (numTitle.Length > 0 ? numTitle : snap.SignboardTitle).ToUpperInvariant();
                var entered = num.InputText.Length > 0 ? num.InputText : "1";
                snap.ModalBody = $"{ModernShopRowParser.CleanText(num.Prompt)}\n\nAmount:  {entered}_";
                snap.ModalPrimaryLabel = snap.IsGamepadActive ? "CONFIRM (A)" : "CONFIRM [Enter]";
                snap.ModalSecondaryLabel = snap.IsGamepadActive ? "CANCEL (B)" : "CANCEL [Esc]";
                break;
            case ShopOverlayKind.MessageBox:
            case ShopOverlayKind.StripMessage:
                snap.ModalTitle = snap.SignboardTitle;
                snap.ModalBody = ModernShopRowParser.CleanText(model.Payloads.MessageBox?.Text);
                snap.ModalPrimaryLabel = snap.IsGamepadActive ? "CONTINUE (A)" : "CONTINUE [Enter]";
                snap.ModalSecondaryLabel = string.Empty;
                break;
            default:
                snap.HasModal = false;
                break;
        }

        var maxBtn = (snap.ModalThirdLabel.Length > 0 ? 2 : (snap.ModalSecondaryLabel.Length > 0 ? 1 : 0));
        snap.SelectedModalButton = Math.Clamp(snap.SelectedModalButton, 0, maxBtn);
    }
}
