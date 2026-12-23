namespace ArenaRE;

/// <summary>
/// Manages the two-layer Modern UI entity stack (persistent base view + floating overlay view)
/// and tracks screen/modal sync keys for <see cref="AppModernUiHost"/>.
/// </summary>
[App]
public class ModernScreenLayerStack(
    RootUi ui,
    ModernPlayScreenViews playViews,
    ModernMenuScreenViews menuViews,
    ModernStartupScreenViews startupViews)
{
    private StackState state;

    /// <summary>Gets the mounted persistent base screen kind.</summary>
    public ModernScreenKind BaseKind => state.BaseKind;

    /// <summary>Gets the mounted floating overlay screen kind.</summary>
    public ModernScreenKind OverlayKind => state.OverlayKind;

    /// <summary>Gets whether any Modern UI screen or overlay is currently mounted.</summary>
    public bool IsOwningScreen => state.BaseKind != ModernScreenKind.None || state.OverlayKind != ModernScreenKind.None;

    /// <summary>Mounts <paramref name="kind"/> on the persistent base layer, replacing any previous base/overlay tree.</summary>
    public void EnsureBase(ModernScreenKind kind, Func<EntMut> create)
    {
        if (state.BaseKind == kind && state.BaseNode.IsAlive)
            return;

        UnmountKeyboard();
        UnmountOverlay();
        UnmountBase();
        state.BaseNode = create();
        state.BaseKind = kind;
    }

    /// <summary>Mounts <paramref name="kind"/> on the floating overlay layer above the persistent base layer.</summary>
    public void EnsureOverlay(ModernScreenKind kind, Func<EntMut> create)
    {
        if (state.OverlayKind == kind && state.OverlayNode.IsAlive)
            return;

        UnmountKeyboard();
        UnmountOverlay();
        state.OverlayNode = create();
        state.OverlayNode.Mutate().IsFloatingV(true);
        state.OverlayKind = kind;
    }

    /// <summary>Mounts the shared virtual keyboard on top of all base and overlay layers.</summary>
    public void EnsureKeyboard(Func<EntMut> create)
    {
        if (state.KeyboardNode.IsAlive)
            return;

        state.KeyboardNode = create();
        state.KeyboardNode.Mutate().IsFloatingV(true);
    }

    /// <summary>Unmounts the floating virtual keyboard layer if present.</summary>
    public void UnmountKeyboard()
    {
        if (state.KeyboardNode.IsAlive)
            NodesRemove(ui.Default.Root, state.KeyboardNode);

        state.KeyboardNode = default;
    }

    /// <summary>Unmounts any active floating overlay view and resets its view state.</summary>
    public void UnmountOverlay()
    {
        if (state.OverlayNode.IsAlive)
            NodesRemove(ui.Default.Root, state.OverlayNode);

        ResetView(state.OverlayKind);
        state.OverlayNode = default;
        state.OverlayKind = ModernScreenKind.None;
    }

    /// <summary>Unmounts any active base view and resets its view state.</summary>
    public void UnmountBase()
    {
        if (state.BaseNode.IsAlive)
            NodesRemove(ui.Default.Root, state.BaseNode);

        ResetView(state.BaseKind);
        state.BaseNode = default;
        state.BaseKind = ModernScreenKind.None;
    }

    /// <summary>Unmounts both the overlay and base Modern UI layers cleanly.</summary>
    public void UnmountAll()
    {
        UnmountKeyboard();
        menuViews.VirtualKeyboard.Reset();
        UnmountOverlay();
        UnmountBase();
    }

    private void ResetView(ModernScreenKind kind)
    {
        switch (kind)
        {
            case ModernScreenKind.GameplayHud: playViews.Hud.Reset(); break;
            case ModernScreenKind.ParchmentScroll: playViews.Scroll.Reset(); break;
            case ModernScreenKind.CharSheet: playViews.CharSheet.Reset(); break;
            case ModernScreenKind.NpcTalk: playViews.NpcTalk.Reset(); break;
            case ModernScreenKind.Shop: playViews.Shop.Reset(); break;
            case ModernScreenKind.Spellmaker: playViews.Spellmaker.Reset(); break;
            case ModernScreenKind.EscapeMenu: menuViews.Escape.Reset(); break;
            case ModernScreenKind.SaveLoad: menuViews.SaveLoad.Reset(); break;
            case ModernScreenKind.CampStatus: menuViews.CampStatus.Reset(); break;
            case ModernScreenKind.PlayModals: menuViews.PlayModals.Reset(); break;
            case ModernScreenKind.Controls: menuViews.Controls.Reset(); break;
            case ModernScreenKind.Cutscene: startupViews.Cutscene.Reset(); break;
        }
    }

    private struct StackState
    {
        public EntMut BaseNode;
        public ModernScreenKind BaseKind;
        public EntMut OverlayNode;
        public ModernScreenKind OverlayKind;
        public EntMut KeyboardNode;
    }
}
