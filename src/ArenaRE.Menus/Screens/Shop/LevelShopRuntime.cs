namespace ArenaRE;

/// <summary>Owns all mutable runtime state for the active building service screen across its controllers.</summary>
[Level]
public class LevelShopRuntime(LevelShopSessionData data, LevelShopSubmodalData submodals)
{
    private readonly ShopTransitionBuffers transitions = new();
    private ShopTransitionFlags flags;
    private ShopOverlayKind lastMenuOverlay;
    private ShopMenuPage lastMenuPage;
    private SpellmakerSubOverlayKind lastSpellmakerSubOverlay;
    private bool wasTransitioning;
    private (Vec2i BoundedPos, Vec2i RawPos)? pendingMenuExitCursor;

    /// <summary>Gets the core building, stock, navigation, and haggle state.</summary>
    public LevelShopSessionData Data => data;

    /// <summary>Gets the numeric prompt, Yes/No prompt, message box, and Spellmaker state.</summary>
    public LevelShopSubmodalData Submodals => submodals;

    /// <summary>Gets the pixel dissolve, palette upload, and backdrop snapshot buffers.</summary>
    public ShopTransitionBuffers Transitions => transitions;

    /// <summary>Gets a mutable reference to the transition hold and overlay flags.</summary>
    public ref ShopTransitionFlags Flags => ref flags;

    /// <summary>Resets all per-visit overlays, prompts, and buffers on shop entry.</summary>
    public void ResetForLoad(Vec2i cursorPos)
    {
        ref var nav = ref data.Nav;
        nav.ActiveMenuPage = ShopMenuPage.Root;
        nav.ActiveListPurpose = ShopListPurpose.None;
        nav.ActiveOverlay = ShopOverlayKind.None;
        nav.ListScroll = 0;
        nav.ListSelected = 0;
        nav.CursorPos = cursorPos;
        nav.StackedMenuOpenCursor = cursorPos;
        lastMenuOverlay = ShopOverlayKind.None;
        lastMenuPage = ShopMenuPage.Root;
        lastSpellmakerSubOverlay = SpellmakerSubOverlayKind.None;
        wasTransitioning = true;

        ref var haggleFlow = ref data.HaggleFlow;
        haggleFlow.Phase = ShopHagglePhase.Menu;
        haggleFlow.PressKeyExits = false;
        data.InputBuffer.Clear();

        ref var num = ref submodals.Numeric;
        num.IsDosMenuScrnPrompt = false;
        num.MaxDigits = 6;

        ref var box = ref submodals.MessageBox;
        box.Text = string.Empty;
        box.Color = 0x60;
        box.OnDismiss = null;

        ref var sm = ref submodals.SpellmakerEditor;
        sm.SubOverlay = SpellmakerSubOverlayKind.None;
        sm.EditingName = false;
        sm.NameDrawnAtEditY = false;
        submodals.SpellmakerLists.Reset();
        submodals.RepairQuote = new() { InventorySlot = -1, ItemName = string.Empty };

        transitions.PendingDissolveAction = null;
        flags.LingeringHaggleButtonsImg = null;
        flags.UseTransitionPixels = false;
        flags.VisitedSpellmaker = false;
        flags.HudDirtyOnExit = false;
        flags.PendingTavernProfileRoll = false;
        pendingMenuExitCursor = null;
    }

    /// <summary>Records the bounded and raw classic cursor positions active when exiting from a stacked shop menu.</summary>
    public void CaptureMenuExitCursor(Vec2i boundedPos, Vec2i rawPos) =>
        pendingMenuExitCursor = (boundedPos, rawPos);

    /// <summary>Consumes any captured stacked-menu exit cursor pair, falling back to <paramref name="fallbackRawPos"/>.</summary>
    public (Vec2i BoundedPos, Vec2i RawPos) ConsumeMenuExitCursor(Vec2i fallbackRawPos)
    {
        if (pendingMenuExitCursor is { } captured)
        {
            pendingMenuExitCursor = null;
            return captured;
        }

        return (fallbackRawPos, fallbackRawPos);
    }

    /// <summary>Clears any pending stacked-menu exit cursor handoff.</summary>
    public void ClearMenuExitCursor() => pendingMenuExitCursor = null;

    /// <summary>
    /// Resolves the effective classic cursor position, keeping a clamped stacked-menu exit position until the pointer moves.
    /// </summary>
    public Vec2i ResolveCursorPosition(Vec2i rawPos, bool isModernUiActive)
    {
        if (isModernUiActive || pendingMenuExitCursor is not { } captured)
            return rawPos;

        if (captured.RawPos == rawPos)
            return captured.BoundedPos;

        pendingMenuExitCursor = null;
        return rawPos;
    }

    /// <summary>Captures the opening cursor position whenever a classic stacked menu becomes newly active.</summary>
    public void SyncStackedMenuOpenCursor(bool isTransitioning)
    {
        ref var nav = ref data.Nav;
        var smSub = submodals.SpellmakerEditor.SubOverlay;
        var shopMenuChanged = wasTransitioning || lastMenuOverlay != ShopOverlayKind.None || lastMenuPage != nav.ActiveMenuPage;
        var enteredShopMenu = !isTransitioning && nav.ActiveOverlay == ShopOverlayKind.None && shopMenuChanged;
        var smOverlayChanged = wasTransitioning || lastMenuOverlay != ShopOverlayKind.Spellmaker;
        var smSubChanged = smOverlayChanged || lastSpellmakerSubOverlay != SpellmakerSubOverlayKind.EffectsActionMenu;
        var isSmActionMenu = nav.ActiveOverlay == ShopOverlayKind.Spellmaker && smSub == SpellmakerSubOverlayKind.EffectsActionMenu;
        var enteredSmMenu = !isTransitioning && isSmActionMenu && smSubChanged;

        if (enteredShopMenu || enteredSmMenu)
            nav.StackedMenuOpenCursor = nav.CursorPos;

        lastMenuOverlay = nav.ActiveOverlay;
        lastMenuPage = nav.ActiveMenuPage;
        lastSpellmakerSubOverlay = smSub;
        wasTransitioning = isTransitioning;
    }

    /// <summary>Switches the active overlay to a scrollable list reset to row zero.</summary>
    public void OpenList(ShopListPurpose purpose)
    {
        ref var nav = ref data.Nav;
        nav.ActiveListPurpose = purpose;
        nav.ActiveOverlay = ShopOverlayKind.List;
        nav.ListScroll = 0;
        nav.ListSelected = 0;
    }

    /// <summary>Opens the numeric input prompt overlay with the supplied heading, prompt, digits, and mode.</summary>
    public void BeginNumericInput(
        ShopNumericPromptPurpose purpose,
        int targetIndex,
        string title,
        string prompt,
        string? hint,
        string initialDigits,
        int maxDigits,
        bool isDosMenuScrnPrompt)
    {
        ref var num = ref submodals.Numeric;
        num.Purpose = purpose;
        num.TargetIndex = targetIndex;
        num.Title = title;
        num.Prompt = prompt;
        num.Hint = hint;
        num.MaxDigits = maxDigits;
        num.IsDosMenuScrnPrompt = isDosMenuScrnPrompt;
        data.InputBuffer.Clear();
        data.InputBuffer.Append(initialDigits);
        data.Nav.ActiveOverlay = ShopOverlayKind.NumericInput;
    }

    /// <summary>Opens the Yes/No (or optional 3-choice) confirmation overlay.</summary>
    public void BeginYesNo(
        ShopYesNoPurpose purpose,
        int payloadIndex,
        string title,
        string body,
        string yesLabel,
        string noLabel,
        string? thirdLabel)
    {
        ref var yn = ref submodals.YesNo;
        yn.Purpose = purpose;
        yn.PayloadIndex = payloadIndex;
        yn.Title = title;
        yn.Body = body;
        yn.YesLabel = yesLabel;
        yn.NoLabel = noLabel;
        yn.ThirdLabel = thirdLabel;
        data.Nav.StackedMenuOpenCursor = data.Nav.CursorPos;
        data.Nav.ActiveOverlay = ShopOverlayKind.YesNo;
    }

    /// <summary>Opens a click-to-dismiss message inside the bottom <c>MENUSCRN.IMG</c> text strip.</summary>
    public void ShowStripMessage(string text) => ShowStripMessageCore(text, LevelShopModalRenderer.DefaultStripTextX, null);

    /// <summary>Opens a click-to-dismiss dialog strip message at the dialog left margin inside <c>MENUSCRN.IMG</c>.</summary>
    public void ShowDialogStripMessage(string text) => ShowStripMessageCore(text, LevelShopModalRenderer.DialogStripTextX, null);

    /// <summary>Opens a click-to-dismiss strip message with a callback invoked upon dismissal.</summary>
    public void ShowStripMessage(string text, Action onDismiss) =>
        ShowStripMessageCore(text, LevelShopModalRenderer.DefaultStripTextX, onDismiss);

    private void ShowStripMessageCore(string text, int stripTextX, Action? onDismiss)
    {
        ref var box = ref submodals.MessageBox;
        box.Text = text;
        box.Color = 0xC0;
        box.StripTextX = stripTextX;
        box.OnDismiss = onDismiss;
        data.Nav.StatusMessage = string.Empty;
        data.Nav.ActiveOverlay = ShopOverlayKind.StripMessage;
    }
}
