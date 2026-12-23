namespace ArenaRE;

/// <summary>
/// Classic building service UI state hosting Equipment Stores, Mages Guilds (with interactive <c>SPELLMKR.IMG</c>),
/// Taverns, Temples, and Royal/Imperial Palaces.
/// </summary>
[Level]
public class ShopServiceState(
    AppMenuHost menuHost,
    LevelShopRuntime runtime,
    LevelShopContextLoader contextLoader,
    LevelShopTransitions transitions,
    LevelShopModalController modals,
    LevelShopHaggleController haggleController,
    LevelShopSpellmakerController spellmakerController,
    LevelShopTavernQuestController tavernQuests) : State, ITextEntryScreen
{
    /// <summary>Gets whether a classic palette fade, palette upload/hold, or pixel dissolve is active.</summary>
    public bool IsTransitioning => runtime.Transitions.Fade.IsFading || menuHost.Dissolve.IsActive;

    /// <summary>Gets whether a 62-retrace pixel dissolve is currently active.</summary>
    public bool IsDissolving => menuHost.Dissolve.IsActive;

    /// <summary>Gets whether the active shop overlay is a full-screen 2D screen (<c>SPELLMKR.IMG</c> or <c>BUYSPELL.IMG</c>).</summary>
    public bool IsFullScreen2DOverlay =>
        runtime.Data.Nav.ActiveOverlay is ShopOverlayKind.Spellmaker or ShopOverlayKind.SpellPreview;

    /// <summary>Gets the active shop overlay kind for Modern UI coordination.</summary>
    public ShopOverlayKind CurrentOverlay => runtime.Data.Nav.ActiveOverlay;

    /// <summary>Gets the mutable shop runtime state.</summary>
    public LevelShopRuntime Runtime => runtime;

    /// <summary>Returns whether <paramref name="pos"/> lies on the active shop list's scroll controls.</summary>
    public bool IsPointOnListScrollControl(Vec2i pos) => modals.IsPointOnListScrollControl(pos);

    /// <summary>Clears any pending stacked-menu cursor warp so an explicit click uses the true cursor position.</summary>
    public void ClearPendingCursorOverride()
    {
        runtime.Data.Nav.StackedMenuOpenCursor = new(-1, -1);
        runtime.ClearMenuExitCursor();
    }

    /// <inheritdoc />
    public bool IsTextEntryActive
    {
        get
        {
            var overlay = runtime.Data.Nav.ActiveOverlay;

            if (overlay == ShopOverlayKind.Spellmaker)
                return runtime.Submodals.SpellmakerEditor.EditingName;

            if (menuHost.IsModernUiActive)
                return false;

            if (overlay == ShopOverlayKind.NumericInput)
                return true;

            return overlay == ShopOverlayKind.Haggle && haggleController.IsTextEntryActive;
        }
    }

    /// <summary>Builds the current immutable <see cref="ShopRenderModel"/> snapshot for Modern UI.</summary>
    public ShopRenderModel BuildModernRenderModel() => transitions.BuildModernRenderModel();

    /// <summary>Selects a shop menu option by index from Modern UI.</summary>
    public void ModernSelectMenuOption(int index) => modals.ModernSelectMenuOption(index);

    /// <summary>Steps back from a shop submenu or leaves the building from Modern UI.</summary>
    public void ModernBackFromMenu() => modals.ModernBackFromMenu();

    /// <summary>Selects an item row from the active shop list from Modern UI.</summary>
    public void ModernSelectListItem(int index) => modals.ModernSelectListItem(index);

    /// <summary>Closes the active shop list back to the shop menu from Modern UI.</summary>
    public void ModernCloseList() => modals.ModernCloseList();

    /// <summary>Commits a Yes/No/Third modal choice from Modern UI.</summary>
    public void ModernCommitYesNo(int choice) => modals.ModernCommitYesNo(choice);

    /// <summary>Dismisses the active shop message box from Modern UI.</summary>
    public void ModernDismissMessageBox() => modals.ModernDismissMessageBox();

    /// <summary>Commits or cancels the active numeric input modal from Modern UI.</summary>
    public void ModernResolveNumeric(bool commit) => modals.ModernResolveNumeric(commit);

    /// <summary>Buys or backs out of the Mages Guild spell preview from Modern UI.</summary>
    public void ModernResolveSpellPreview(bool buy) => modals.ModernResolveSpellPreview(buy);

    /// <summary>Accepts the current merchant asking/offered price in Modern UI haggling.</summary>
    public void ModernHaggleAccept() => haggleController.ModernAcceptCurrentPrice();

    /// <summary>Submits a counter-offer amount in Modern UI haggling.</summary>
    public void ModernHaggleOffer(uint amount) => haggleController.ModernSubmitOffer(amount);

    /// <summary>Walks away from the active haggle session from Modern UI.</summary>
    public void ModernHaggleWalkAway() => haggleController.ModernWalkAway();

    /// <summary>Toggles repair gold vs repair days negotiation mode from Modern UI.</summary>
    public void ModernHaggleToggleRepairDays() => haggleController.ModernToggleRepairDays();

    /// <summary>Dispatches a Modern UI Spellmaker command action.</summary>
    public void ModernSpellmakerAction(int action) => spellmakerController.ModernInvokeAction(action);

    /// <summary>Opens an existing Spellmaker effect slot or the add-effect picker from Modern UI.</summary>
    public void ModernSpellmakerClickSlot(int slotIndex) => spellmakerController.ModernClickSlot(slotIndex);

    /// <summary>Selects an item in the Spellmaker Effects action submenu from Modern UI.</summary>
    public void ModernSpellmakerSelectActionMenu(int index) => spellmakerController.ModernSelectActionMenu(index);

    /// <summary>Selects a row in the Spellmaker picker list from Modern UI.</summary>
    public void ModernSpellmakerSelectPickerRow(int index) => spellmakerController.ModernSelectPickerRow(index);

    /// <summary>Steps a parameter control on the active Spellmaker Effect Form from Modern UI.</summary>
    public void ModernSpellmakerStepForm(int controlIndex, int direction) =>
        spellmakerController.ModernStepFormControl(controlIndex, direction);

    /// <summary>Cancels the active Spellmaker action menu or picker overlay from Modern UI.</summary>
    public void ModernSpellmakerCancelSubOverlay() => spellmakerController.ModernCancelSubOverlay();

    /// <summary>Updates the active Spellmaker spell name buffer from Modern UI.</summary>
    public void ModernSpellmakerSetName(string name) => spellmakerController.ModernSetSpellName(name);

    /// <summary>Commits or cancels Spellmaker name editing from Modern UI.</summary>
    public void ModernSpellmakerFinishNameEdit(bool commit) => spellmakerController.ModernFinishNameEdit(commit);

    /// <summary>Configures which building service kind to present upon <see cref="Load"/>.</summary>
    public void Configure(ArenaShopKind kind) => runtime.Data.BuildingIdentity.ShopKind = kind;

    /// <inheritdoc />
    public override void Load()
    {
        runtime.ResetForLoad(menuHost.CursorPosition);
        ref var haggleFlow = ref runtime.Data.HaggleFlow;
        haggleFlow.DialoguePages = null;
        haggleFlow.PageIndex = 0;
        haggleFlow.OnEntryInformantComplete = null;
        contextLoader.InitializeForVisit();
        transitions.CaptureBackdropAndStartEntryHold(HandleEntryHoldComplete);
    }

    /// <inheritdoc />
    public override void Update(double delta)
    {
        if (menuHost.IsOverlayCapturingInput)
            return;

        runtime.Data.Nav.CursorPos = runtime.ResolveCursorPosition(menuHost.CursorPosition, menuHost.IsModernUiActive);

        if (transitions.StepTransitions(delta))
        {
            runtime.SyncStackedMenuOpenCursor(IsTransitioning);
            return;
        }

        runtime.SyncStackedMenuOpenCursor(IsTransitioning);

        if (menuHost.Overlay.IsModernUiOwningScreen)
        {
            if (runtime.Data.Nav.ActiveOverlay == ShopOverlayKind.Spellmaker && runtime.Submodals.SpellmakerEditor.EditingName)
                spellmakerController.ModernPollNameEdit();

            runtime.SyncStackedMenuOpenCursor(IsTransitioning);
            return;
        }

        UpdateActiveOverlay();
        runtime.SyncStackedMenuOpenCursor(IsTransitioning);
    }

    private void UpdateActiveOverlay()
    {
        switch (runtime.Data.Nav.ActiveOverlay)
        {
            case ShopOverlayKind.Spellmaker:
                spellmakerController.UpdateSpellmakerOverlay();
                break;

            case ShopOverlayKind.SpellPreview:
                modals.UpdateSpellPreviewOverlay();
                break;

            case ShopOverlayKind.Haggle:
                haggleController.UpdateHaggleOverlay();
                break;

            case ShopOverlayKind.NumericInput:
                modals.UpdateNumericInputOverlay();
                break;

            case ShopOverlayKind.YesNo:
                modals.UpdateYesNoOverlay();
                break;

            case ShopOverlayKind.MessageBox:
                modals.UpdateMessageBoxOverlay();
                break;

            case ShopOverlayKind.StripMessage:
                modals.UpdateStripMessageOverlay();
                break;

            case ShopOverlayKind.List:
                modals.UpdateListOverlay();
                break;

            default:
                modals.UpdateMenuOverlay();
                break;
        }
    }

    /// <inheritdoc />
    public override void Render() => transitions.RenderFrame();

    private void HandleEntryHoldComplete()
    {
        if (runtime.Data.BuildingIdentity.ShopKind == ArenaShopKind.Tavern)
        {
            runtime.Data.HaggleFlow.OnEntryInformantComplete = contextLoader.BeginEntryQuestTalkIfPending;

            if (tavernQuests.TryHandleArtifactInformant())
                return;

            runtime.Data.HaggleFlow.OnEntryInformantComplete = null;
        }

        contextLoader.BeginEntryQuestTalkIfPending();
    }
}
