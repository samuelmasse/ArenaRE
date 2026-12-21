namespace ArenaRE;

/// <summary>Groups shared classic-screen input, asset, framebuffer, dissolve, presentation, and overlay services.</summary>
[App]
public class AppMenuHost(
    AppHostInput input,
    AppAssetCache assets,
    AppUiToolkit ui,
    AppFramebuffer appFramebuffer,
    AppScreenDissolve dissolve,
    AppVulkanPresenter presenter,
    AppRenderSettings renderSettings,
    AppOverlayInput overlay)
{
    /// <summary>Gets the window canvas.</summary>
    public RootCanvas Canvas => input.Canvas;

    /// <summary>Gets the keyboard input reader.</summary>
    public RootKeyboard Keyboard => input.Keyboard;

    /// <summary>Gets the mouse input reader.</summary>
    public RootMouse Mouse => input.Mouse;

    /// <summary>Gets the centralized ArenaRE action bindings and prompt formatter.</summary>
    public AppControls Controls => input.Controls;

    /// <summary>Gets the cached asset loader.</summary>
    public AppAssetCache Assets => assets;

    /// <summary>Gets the classic UI drawing toolkit.</summary>
    public AppUiToolkit Ui => ui;

    /// <summary>Gets the application framebuffer owner.</summary>
    public AppFramebuffer Framebuffer => appFramebuffer;

    /// <summary>Gets the live 320x200 classic indexed framebuffer.</summary>
    public ClassicFramebuffer Screen => appFramebuffer.Screen;

    /// <summary>Gets the classic pixel dissolve service.</summary>
    public AppScreenDissolve Dissolve => dissolve;

    /// <summary>Gets the Vulkan classic framebuffer presenter.</summary>
    public AppVulkanPresenter Presenter => presenter;

    /// <summary>Gets the active Classic/Modern renderer mode and internal render scale settings.</summary>
    public AppRenderSettings RenderSettings => renderSettings;

    /// <summary>Gets whether Modern Vulkan 3D rendering and the Modern UI are both active.</summary>
    public bool IsModernUiActive => renderSettings.IsModernUiActive;

    /// <summary>Gets the live AlvorKit UI overlay capture and hover state.</summary>
    public AppOverlayInput Overlay => overlay;

    /// <summary>Gets whether the perf overlay or Display Settings modal is currently capturing input.</summary>
    public bool IsOverlayCapturingInput => overlay.IsCapturingInput;

    /// <summary>Gets whether the pointer currently hovers an interactive AlvorKit UI control.</summary>
    public bool IsUiMouseHovered => overlay.IsUiMouseHovered;

    /// <summary>Gets whether the Display &amp; Rendering Settings modal is currently open.</summary>
    public bool IsDisplaySettingsOpen => overlay.IsDisplaySettingsOpen;

    /// <summary>Gets whether raw mouse clicks should pass through to the classic screen underneath.</summary>
    public bool CanAcceptRawClick => overlay.CanAcceptRawClick;

    /// <summary>Maps the live mouse cursor into 320x200 classic coordinates.</summary>
    public Vec2i CursorPosition => AppVulkanPresenter.MapWindowToClassic(input.Mouse.Position, input.Canvas.Size);

    /// <summary>Tests whether <paramref name="point"/> lies within <paramref name="bounds"/> inclusively on all edges.</summary>
    public static bool ContainsInclusive(Box2i bounds, Vec2i point) =>
        point.X >= bounds.Min.X
        && point.Y >= bounds.Min.Y
        && point.X <= bounds.Max.X
        && point.Y <= bounds.Max.Y;
}
