namespace ArenaRE;

/// <summary>Single 64x64 texture slot entry mapped to a 1-based .INF texture ID.</summary>
public readonly record struct InfTextureSlot(int TextureId, string AssetName, int SetFrameIndex, bool IsFloorSection);
