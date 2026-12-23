namespace ArenaRE;

/// <summary>Uploaded per-frame Vulkan vertex buffer handles and vertex counts for Modern 3D scene subpasses.</summary>
public readonly record struct UploadedSceneStreams(
    (VkBuffer Buffer, int Count) WorldOpaque,
    (VkBuffer Buffer, int Count) WorldMasked,
    (VkBuffer Buffer, int Count) SpriteOpaque,
    (VkBuffer Buffer, int Count) SpriteTranslucent,
    (VkBuffer Buffer, int Count) Sky,
    (VkBuffer Buffer, int Count) Weather);
