namespace ArenaRE;

/// <summary>Level-scoped Vulkan resource ownership layer parented to <see cref="AppVk"/>.</summary>
[Level]
public class LevelVk(AppVk parent) : VkLayer(parent);
