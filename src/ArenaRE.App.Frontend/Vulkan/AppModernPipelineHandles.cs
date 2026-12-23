namespace ArenaRE;

/// <summary>Compiled Vulkan layouts and pipelines owned by <see cref="AppModernPipelines"/>.</summary>
public readonly record struct AppModernPipelineHandles(
    AppModernSceneHandles Scene,
    AppModernSpriteHandles Sprite,
    AppModernOverlayHandles Overlay);
