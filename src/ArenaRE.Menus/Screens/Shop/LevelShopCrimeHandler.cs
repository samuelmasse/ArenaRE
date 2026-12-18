namespace ArenaRE;

/// <summary>Triggers guard alerts and closes the active building screen when a theft or sneak attempt fails loudly.</summary>
[Level]
public class LevelShopCrimeHandler(
    AppAudio audio,
    LevelAiSystem ai,
    LevelShopRuntime runtime,
    LevelShopTransitions transitions)
{
    /// <summary>Sets the alert message, plays the guard warning sound, alerts city guards, and exits to level gameplay.</summary>
    public void TriggerCrimeGuardsAndClose(string alertMessage)
    {
        runtime.Data.Nav.StatusMessage = alertMessage;
        audio.PlaySfx("HALT.VOC", 0.95f, 0f);
        ai.AlertCityGuards();
        transitions.ExitShopToLevel();
    }
}
