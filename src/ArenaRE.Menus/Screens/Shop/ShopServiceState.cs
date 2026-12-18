namespace ArenaRE;

/// <summary>
/// Classic building service UI state hosting Equipment Stores, Mages Guilds (with interactive <c>SPELLMKR.IMG</c>),
/// Taverns, Temples, and Royal/Imperial Palaces.
/// </summary>
[Level]
public class ShopServiceState(
    AppAudio audio,
    AppMenuHost menuHost,
    LevelShopRuntime runtime,
    LevelShopContextLoader contextLoader,
    LevelShopTransitions transitions,
    LevelShopModalController modals,
    LevelShopHaggleController haggleController,
    LevelShopSpellmakerController spellmakerController) : State, ITextEntryScreen
{
    /// <inheritdoc />
    public bool IsTextEntryActive =>
        runtime.Data.Nav.ActiveOverlay == ShopOverlayKind.Haggle
        || runtime.Data.Nav.ActiveOverlay == ShopOverlayKind.NumericInput
        || (runtime.Data.Nav.ActiveOverlay == ShopOverlayKind.Spellmaker && runtime.Submodals.SpellmakerEditor.EditingName);

    /// <summary>Gets whether a classic palette fade, palette upload/hold, or pixel dissolve is active.</summary>
    public bool IsTransitioning => runtime.Transitions.Fade.IsFading || menuHost.Dissolve.IsActive;

    /// <summary>Gets whether a 62-retrace pixel dissolve is currently active.</summary>
    public bool IsDissolving => menuHost.Dissolve.IsActive;

    /// <summary>Configures which building service kind to present upon <see cref="Load"/>.</summary>
    public void Configure(ArenaShopKind kind) => runtime.Data.BuildingIdentity.ShopKind = kind;

    /// <inheritdoc />
    public override void Load()
    {
        runtime.ResetForLoad(menuHost.CursorPosition);
        contextLoader.InitializeForVisit();
        transitions.CaptureBackdropAndStartEntryHold();
    }

    /// <inheritdoc />
    public override void Update(double delta)
    {
        if (menuHost.IsOverlayCapturingInput)
            return;

        if (menuHost.Keyboard.IsKeyPressed(Keys.F6))
            audio.ToggleMusicBackend();

        runtime.Data.Nav.CursorPos = menuHost.CursorPosition;

        if (transitions.StepTransitions(delta))
            return;

        switch (runtime.Data.Nav.ActiveOverlay)
        {
            case ShopOverlayKind.Spellmaker:
                spellmakerController.UpdateSpellmakerOverlay();
                return;

            case ShopOverlayKind.SpellPreview:
                modals.UpdateSpellPreviewOverlay();
                return;

            case ShopOverlayKind.Haggle:
                haggleController.UpdateHaggleOverlay();
                return;

            case ShopOverlayKind.NumericInput:
                modals.UpdateNumericInputOverlay();
                return;

            case ShopOverlayKind.YesNo:
                modals.UpdateYesNoOverlay();
                return;

            case ShopOverlayKind.MessageBox:
                modals.UpdateMessageBoxOverlay();
                return;

            case ShopOverlayKind.List:
                modals.UpdateListOverlay();
                return;

            default:
                modals.UpdateMenuOverlay();
                return;
        }
    }

    /// <inheritdoc />
    public override void Render() => transitions.RenderFrame();
}
