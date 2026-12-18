namespace ArenaRE;

/// <summary>Per-frame-in-flight auto-growing host-visible Vulkan vertex buffer ring owned by <see cref="LevelVk"/>.</summary>
public unsafe class LevelVulkanVertexRing<TVertex>(LevelVk vk, int initialCapacity) where TVertex : unmanaged
{
    private readonly VulkanBuffer[] buffers = new VulkanBuffer[VulkanGraphicsSession.FramesInFlight];
    private readonly int[] capacities = new int[VulkanGraphicsSession.FramesInFlight];
    private readonly int initialCap = Math.Max(64, initialCapacity);

    /// <summary>Uploads <paramref name="vertices"/> into slot <paramref name="slot"/> and returns buffer and count.</summary>
    public (VkBuffer Buffer, int Count) Upload(int slot, ReadOnlySpan<TVertex> vertices)
    {
        if (vertices.IsEmpty)
            return (default, 0);

        EnsureCapacity(slot, vertices.Length);
        var dst = new Span<TVertex>((void*)buffers[slot].MappedPointer, vertices.Length);
        vertices.CopyTo(dst);
        return (buffers[slot].Buffer, vertices.Length);
    }

    private void EnsureCapacity(int slot, int required)
    {
        if (capacities[slot] >= required && !buffers[slot].Buffer.IsNull)
            return;

        if (!buffers[slot].Buffer.IsNull)
            vk.Retire(buffers[slot]);

        var next = Math.Max(initialCap, capacities[slot] * 2);

        while (next < required)
            next *= 2;

        var bytes = (ulong)next * (ulong)sizeof(TVertex);
        buffers[slot] = vk.CreateBuffer(bytes, VkBufferUsageFlags.VertexBuffer, VulkanMemoryUsage.CpuToGpu);
        capacities[slot] = next;
    }
}
