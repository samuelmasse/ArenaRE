namespace ArenaRE;

/// <summary>Timed top-banner HUD message, bottom-viewport level trigger text, and status effect message state.</summary>
public class PlayerMotorMessages
{
    /// <summary>Sticky message duration sentinel refreshed every input tick while a targeted world spell is armed.</summary>
    public const int StickyMessageTicks = 0xFFFE;

    private string? hudMessage;
    private int messageTicks;
    private string? levelText;
    private Vec2i levelTextTile;
    private int levelTextTicks;
    private int? levelTextFixedStartY;
    private string? effectMessage;
    private int effectMessageTicks;

    /// <summary>Gets the active timed top-banner HUD status message, if any.</summary>
    public string? HudMessage => messageTicks > 0 ? hudMessage : null;
    /// <summary>Gets remaining ticks for <see cref="HudMessage"/>.</summary>
    public int HudMessageTicks => messageTicks;
    /// <summary>Gets the active bottom-viewport floor/level trigger text, if any.</summary>
    public string? LevelText => levelTextTicks > 0 ? levelText : null;
    /// <summary>Gets remaining ticks for <see cref="LevelText"/>.</summary>
    public int LevelTextTicks => levelTextTicks;
    /// <summary>Gets the trigger tile holding <see cref="LevelText"/>.</summary>
    public Vec2i LevelTextTile => levelTextTile;
    /// <summary>Gets an optional fixed top Y coordinate for <see cref="LevelText"/>.</summary>
    public int? LevelTextFixedStartY => levelTextTicks > 0 ? levelTextFixedStartY : null;
    /// <summary>Gets the active bottom-viewport status effect message, if any.</summary>
    public string? EffectMessage => effectMessageTicks > 0 ? effectMessage : null;

    /// <summary>Shows a timed top-banner HUD notification for <paramref name="ticks"/> ticks.</summary>
    public void ShowMessage(string text, int ticks)
    {
        hudMessage = text;
        messageTicks = Math.Max(1, ticks);
    }

    /// <summary>Overwrites an active timed HUD message text in place without altering its remaining ticks.</summary>
    public void ReplaceActiveMessageText(string text)
    {
        if (messageTicks > 0)
            hudMessage = text;
    }

    /// <summary>Clears any prior sticky prompt and re-arms <paramref name="promptText"/> while <paramref name="active"/> is set.</summary>
    public void SyncStickyPrompt(bool active, string promptText)
    {
        if (messageTicks is StickyMessageTicks or (StickyMessageTicks - 1))
        {
            hudMessage = null;
            messageTicks = 0;
        }

        if (active && promptText.Length > 0)
        {
            hudMessage = promptText;
            messageTicks = StickyMessageTicks;
        }
    }

    /// <summary>Displays bottom-viewport level trigger text using the default 40-tick duration.</summary>
    public void ShowLevelText(string text, Vec2i triggerTile) => ShowLevelText(text, triggerTile, 40, null);

    /// <summary>Displays bottom-viewport level trigger text with explicit duration and optional fixed top Y.</summary>
    public void ShowLevelText(string text, Vec2i triggerTile, int ticks, int? fixedStartY)
    {
        levelText = text;
        levelTextTile = triggerTile;
        levelTextTicks = Math.Max(1, ticks);
        levelTextFixedStartY = fixedStartY;
    }

    /// <summary>Displays a transient bottom-viewport status effect message using the default 15-tick duration.</summary>
    public void ShowEffectMessage(string text) => ShowEffectMessage(text, 15);

    /// <summary>Displays a transient bottom-viewport status effect message for <paramref name="ticks"/> ticks.</summary>
    public void ShowEffectMessage(string text, int ticks)
    {
        effectMessage = text;
        effectMessageTicks = Math.Max(1, ticks);
    }

    /// <summary>Clears any active top-banner HUD message.</summary>
    public void ClearHudMessage()
    {
        hudMessage = null;
        messageTicks = 0;
    }

    /// <summary>Clears any active bottom-viewport floor/level trigger text.</summary>
    public void ClearLevelText()
    {
        levelText = null;
        levelTextTicks = 0;
        levelTextFixedStartY = null;
    }

    /// <summary>Restores HUD and level text fields from a checkpoint snapshot.</summary>
    public void Restore(
        string? savedHudMessage,
        int savedHudMessageTicks,
        string? savedLevelText,
        int savedLevelTextTicks,
        Vec2i savedLevelTextTile,
        int? savedLevelTextFixedStartY)
    {
        hudMessage = savedHudMessage;
        messageTicks = savedHudMessageTicks;
        levelText = savedLevelText;
        levelTextTicks = savedLevelTextTicks;
        levelTextTile = savedLevelTextTile;
        levelTextFixedStartY = savedLevelTextFixedStartY;
    }

    /// <summary>Returns whether level text will still suppress effect messages on this tick.</summary>
    public bool WillLevelTextSuppressEffectMessage(Vec2i cameraTile)
    {
        if (levelTextTicks <= 0)
            return false;

        if (levelTextTicks > 1)
            return true;

        return cameraTile.X == levelTextTile.X && cameraTile.Y == levelTextTile.Y;
    }

    /// <summary>Decrements only the top-banner HUD message timer.</summary>
    public void StepHudMessageTimer()
    {
        if (messageTicks > 0)
            messageTicks--;
    }

    /// <summary>Decrements only bottom-viewport level trigger text and status effect message timers.</summary>
    public void StepLevelAndEffectTimers(Vec2i cameraTile)
    {
        if (levelTextTicks > 0 && (cameraTile.X != levelTextTile.X || cameraTile.Y != levelTextTile.Y))
        {
            levelTextTicks--;

            if (levelTextTicks == 0)
                levelTextFixedStartY = null;
        }

        StepEffectMessageTimer();
    }

    /// <summary>Decrements HUD message, level trigger text, and effect message timers.</summary>
    public void StepTimers(Vec2i cameraTile)
    {
        StepPreClickTimers(cameraTile);
        StepEffectMessageTimer();
    }

    /// <summary>Decrements top-banner HUD message and level trigger text timers prior to actor click handling.</summary>
    public void StepPreClickTimers(Vec2i cameraTile)
    {
        if (messageTicks > 0)
            messageTicks--;

        if (levelTextTicks > 0 && (cameraTile.X != levelTextTile.X || cameraTile.Y != levelTextTile.Y))
        {
            levelTextTicks--;

            if (levelTextTicks == 0)
                levelTextFixedStartY = null;
        }
    }

    /// <summary>Decrements the bottom-viewport status effect message timer when no level trigger text is active.</summary>
    public void StepEffectMessageTimer()
    {
        if (levelTextTicks == 0 && effectMessageTicks > 0)
        {
            effectMessageTicks--;

            if (effectMessageTicks == 0)
                effectMessage = null;
        }
    }
}
