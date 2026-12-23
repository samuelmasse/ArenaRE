namespace ArenaRE;

/// <summary>Compiled Vulkan layouts and graphics pipeline for the Modern HUD, weapon, and modal overlay pass.</summary>
public readonly record struct AppModernOverlayHandles(
    VkDescriptorSetLayout SetLayout,
    VkPipelineLayout PipelineLayout,
    VkPipeline Pipeline);
