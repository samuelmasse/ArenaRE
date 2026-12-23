namespace ArenaRE;

/// <summary>Compiled Vulkan graphics pipelines for Modern opaque, translucent, and sky billboard sprites.</summary>
public readonly record struct AppModernSpriteHandles(
    VkPipeline OpaquePipeline,
    VkPipeline TranslucentPipeline,
    VkPipeline SkyPipeline);
