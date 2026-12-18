namespace ArenaRE;

/// <summary>GPU pipeline, framebuffer image, and palette image handles owned by <see cref="AppVulkanPresenter"/>.</summary>
public struct AppVulkanPresenterState
{
    /// <summary>Active indexed presentation pipeline handles.</summary>
    public AppVulkanPresentPipeline Pipeline;

    /// <summary>Current framebuffer dimensions in pixels.</summary>
    public Vec2u FbSize;

    /// <summary>GPU-only indexed pixel image.</summary>
    public VulkanImage IndexImage;

    /// <summary>Image view for <see cref="IndexImage"/>.</summary>
    public VkImageView IndexView;

    /// <summary>Current layout of <see cref="IndexImage"/>.</summary>
    public VkImageLayout IndexLayout;

    /// <summary>GPU-only 256x1 RGBA8 palette LUT image.</summary>
    public VulkanImage PaletteImage;

    /// <summary>Image view for <see cref="PaletteImage"/>.</summary>
    public VkImageView PaletteView;

    /// <summary>Current layout of <see cref="PaletteImage"/>.</summary>
    public VkImageLayout PaletteLayout;
}
