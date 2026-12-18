namespace ArenaRE;

/// <summary>Player intoxication countdown timers, last cast spell slot, and HUD portrait redraw tracking.</summary>
public class PlayerHudAndDrinkState
{
    private readonly byte[] countdownTimers = new byte[WorldPlayer.CountdownTimerCount + 1];
    private int drinkCount;
    private int drinkTimer;
    private int lastCastSpellSlot = -1;
    private bool hudPortraitDirty = true;
    private int hudPortraitDirtySerial;

    /// <summary>Gets the 5-byte countdown timer block stepped by per-minute countdown ticks.</summary>
    public Span<byte> CountdownTimers => countdownTimers;
    /// <summary>Gets the monotonic counter incremented whenever <see cref="HudPortraitDirty"/> is set true.</summary>
    public int HudPortraitDirtySerial => hudPortraitDirtySerial;

    /// <summary>Gets or sets the tavern drink intoxication counter.</summary>
    public int DrinkCount
    {
        get => drinkCount;
        set
        {
            var clamped = Math.Clamp(value, 0, byte.MaxValue);
            drinkCount = clamped;
            countdownTimers[1] = (byte)clamped;
        }
    }

    /// <summary>Gets or sets the tavern sobering countdown timer.</summary>
    public int DrinkTimer
    {
        get => drinkTimer;
        set
        {
            var clamped = Math.Clamp(value, 0, byte.MaxValue);
            drinkTimer = clamped;
            countdownTimers[0] = (byte)clamped;
        }
    }

    /// <summary>Gets or sets whether the HUD portrait backdrop requires redrawing.</summary>
    public bool HudPortraitDirty
    {
        get => hudPortraitDirty;
        set
        {
            hudPortraitDirty = value;

            if (value)
                hudPortraitDirtySerial++;
        }
    }

    /// <summary>Gets a reference to the last cast spell slot index (-1 when none).</summary>
    public ref int LastCastSpellSlot => ref lastCastSpellSlot;

    /// <summary>Resets intoxication timers and last cast spell slot.</summary>
    public void Reset()
    {
        countdownTimers.AsSpan().Clear();
        drinkCount = 0;
        drinkTimer = 0;
        lastCastSpellSlot = -1;
    }
}
