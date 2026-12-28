namespace ArenaRE;

/// <summary>Groups the main body sub-views mounted by <see cref="AppModernControlsView"/>.</summary>
[App]
public class AppModernControlsBodyViews(
    AppModernControlsKbmListView kbmList,
    AppModernControlsPadListView padList,
    AppModernControlsSettingsView settingsView,
    AppModernControlsKbmAdvancedView kbmAdvanced,
    AppModernControlsPadAdvancedView padAdvanced)
{
    /// <summary>Mounts the KBM list, Controller list, Basic Settings, and Advanced Tuning views.</summary>
    public void Build(EntMut body)
    {
        kbmList.Build(body);
        padList.Build(body);
        settingsView.Build(body);
        kbmAdvanced.Build(body);
        padAdvanced.Build(body);
    }
}
