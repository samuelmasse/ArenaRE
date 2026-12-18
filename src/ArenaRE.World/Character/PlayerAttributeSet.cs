namespace ArenaRE;

/// <summary>Player 256-scale current/base attributes and 16 concurrent dual-phase active timed effect slots.</summary>
public class PlayerAttributeSet
{
    private readonly byte[] attrs256 = new byte[WorldPlayer.AttributeCount];
    private readonly byte[] baseAttrs256 = new byte[WorldPlayer.AttributeCount];
    private readonly ActiveEffectSlot[] activeEffects = CreateEffectSlotArray();

    /// <summary>Gets the current 8 attribute bytes in 256-scale.</summary>
    public Span<byte> Attrs256 => attrs256;
    /// <summary>Gets the base 8 attribute bytes in 256-scale.</summary>
    public Span<byte> BaseAttrs256 => baseAttrs256;
    /// <summary>Gets the 16 dual-phase active timed effect slots.</summary>
    public ActiveEffectSlot[] ActiveEffects => activeEffects;

    /// <summary>Resets all attribute bytes and clears every active effect slot.</summary>
    public void Reset()
    {
        attrs256.AsSpan().Clear();
        baseAttrs256.AsSpan().Clear();

        for (var i = 0; i < activeEffects.Length; i++)
            activeEffects[i].Clear();
    }

    /// <summary>Computes remaining percentage headroom across all 8 base attributes below 100.</summary>
    public int ComputeAttributeRoom()
    {
        Span<int> pct = stackalloc int[WorldPlayer.AttributeCount];

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
            pct[i] = ArenaRng.Attr256ToPercent(baseAttrs256[i]);

        return PlayerXpRules.ComputeAttributeRoom(pct);
    }

    /// <summary>Returns whether all 8 base attribute bytes are already maximized at 0xFF.</summary>
    public bool AreAllBaseAttributesMaxed()
    {
        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
        {
            if (baseAttrs256[i] != 0xFF)
                return false;
        }

        return true;
    }

    /// <summary>Computes the target fatigue limit <c>(Strength + Endurance) &lt;&lt; 6</c>.</summary>
    public ushort ComputeRestFatigueLimit() =>
        (ushort)((attrs256[(int)PlayerAttribute.Strength] + attrs256[(int)PlayerAttribute.Endurance]) << 6);

    /// <summary>Returns whether any active effect slot carries a bit in <paramref name="flagMask"/>.</summary>
    public bool HasActiveStatusEffectFlag(ushort flagMask)
    {
        for (var i = 0; i < activeEffects.Length; i++)
        {
            if (activeEffects[i].Identity.IsActive && (activeEffects[i].Identity.Flags & flagMask) != 0)
                return true;
        }

        return false;
    }

    private static ActiveEffectSlot[] CreateEffectSlotArray()
    {
        var slots = new ActiveEffectSlot[WorldPlayer.ActiveEffectSlotCount];

        for (var i = 0; i < slots.Length; i++)
            slots[i] = new();

        return slots;
    }
}
