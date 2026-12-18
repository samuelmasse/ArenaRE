namespace ArenaRE;

/// <summary>Owned Vulkan pipeline and descriptor handles for indexed Arena framebuffer presentation.</summary>
public readonly record struct AppVulkanPresentPipeline(
    VkDescriptorSetLayout SetLayout,
    VkPipelineLayout PipelineLayout,
    VkDescriptorPool DescriptorPool,
    VkDescriptorSet DescriptorSet,
    VkPipeline Pipeline);
