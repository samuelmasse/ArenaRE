namespace ArenaRE;

/// <summary>Tracks managed spell projectile count and the 32-slot dynamic point-light pool.</summary>
[Level]
public class LevelMagicProjectilePool
{
    private readonly MagicDynamicLightSlot[] dynamicLights = new MagicDynamicLightSlot[LevelMagicConstants.MaxDynamicLights];
    private int dynamicLightCount;
    private int activeProjectileCount;

    /// <summary>Gets or sets the count of active managed spell and light projectiles.</summary>
    public int ActiveProjectileCount
    {
        get => activeProjectileCount;
        set => activeProjectileCount = Math.Max(0, value);
    }

    /// <summary>Allocates a dynamic point-light slot (0..31) or returns -1 when full.</summary>
    public int AddLight(int posX, int posY, ushort radius)
    {
        if (dynamicLightCount >= LevelMagicConstants.MaxDynamicLights)
            return -1;

        for (var i = 0; i < LevelMagicConstants.MaxDynamicLights; i++)
        {
            if (!dynamicLights[i].Active)
            {
                dynamicLights[i] = new() { Active = true, X = posX, Y = posY, Radius = radius };
                dynamicLightCount++;
                return i;
            }
        }

        return -1;
    }

    /// <summary>Frees dynamic point-light slot <paramref name="lightSlot"/>.</summary>
    public void FreeLight(int lightSlot)
    {
        if ((uint)lightSlot >= LevelMagicConstants.MaxDynamicLights || !dynamicLights[lightSlot].Active)
            return;

        dynamicLights[lightSlot] = default;
        dynamicLightCount = Math.Max(0, dynamicLightCount - 1);
    }

    /// <summary>Updates the world XY position of an allocated light slot.</summary>
    public void SetLightPosition(int lightSlot, int posX, int posY)
    {
        if ((uint)lightSlot < LevelMagicConstants.MaxDynamicLights)
        {
            dynamicLights[lightSlot].X = posX;
            dynamicLights[lightSlot].Y = posY;
        }
    }

    /// <summary>Reads the current world XY coordinates of <paramref name="lightSlot"/>, or returns <paramref name="defaultPos"/>.</summary>
    public (int X, int Y) GetLightPosition(int lightSlot, Vec3i defaultPos) =>
        (uint)lightSlot < LevelMagicConstants.MaxDynamicLights
            ? (dynamicLights[lightSlot].X, dynamicLights[lightSlot].Y)
            : (defaultPos.X, defaultPos.Y);

    /// <summary>Clears all dynamic lights and resets active projectile count on floor change.</summary>
    public void Reset()
    {
        dynamicLights.AsSpan().Clear();
        dynamicLightCount = 0;
        activeProjectileCount = 0;
    }
}
