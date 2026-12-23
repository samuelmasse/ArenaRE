namespace ArenaRE;

/// <summary>Compiled Vulkan layouts and graphics pipelines for Modern sky and voxel world passes.</summary>
public readonly record struct AppModernSceneHandles(
    VkDescriptorSetLayout SetLayout,
    VkPipelineLayout PipelineLayout,
    VkPipelineLayout SkyPipelineLayout,
    VkPipeline SkyPipeline,
    VkPipeline WorldOpaquePipeline,
    VkPipeline WorldMaskedPipeline);
