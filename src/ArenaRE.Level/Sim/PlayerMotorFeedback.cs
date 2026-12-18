namespace ArenaRE;

/// <summary>Weapon swing animation and red hurt-flash feedback state for the active player.</summary>
public class PlayerMotorFeedback
{
    private int weaponSwingFrame;
    private int weaponSwingSector;
    private int hurtFlashTicks;
    private int hurtEventSerial;

    /// <summary>Gets or sets active weapon swing frame (0 = idle ready, 1..5 = swinging).</summary>
    public int WeaponSwingFrame
    {
        get => weaponSwingFrame;
        set => weaponSwingFrame = value;
    }

    /// <summary>Gets or sets active weapon swing direction sector (0..15).</summary>
    public int WeaponSwingSector
    {
        get => weaponSwingSector;
        set => weaponSwingSector = value;
    }

    /// <summary>Gets or sets remaining red hurt-flash ticks.</summary>
    public int HurtFlashTicks
    {
        get => hurtFlashTicks;
        set
        {
            hurtFlashTicks = Math.Max(0, value);

            if (hurtFlashTicks > 0)
                hurtEventSerial++;
        }
    }

    /// <summary>Gets a monotonically incremented counter raised whenever hurt flash is armed.</summary>
    public int HurtEventSerial => hurtEventSerial;

    /// <summary>Decrements remaining hurt-flash ticks by one if active.</summary>
    public void StepHurtFlash()
    {
        if (hurtFlashTicks > 0)
            hurtFlashTicks--;
    }
}
