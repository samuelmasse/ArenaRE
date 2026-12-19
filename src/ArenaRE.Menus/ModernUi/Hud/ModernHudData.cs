namespace ArenaRE;

/// <summary>Computes and caches live gameplay HUD snapshot values, location/clock text, keys, and dynamic sprites.</summary>
[App]
public class ModernHudData(
    ArenaRetroDynamicSprites dynamicSprites,
    AppArenaContent content,
    RootInputActions inputActions,
    RootUiCursor uiCursor)
{
    /// <summary>Ordered classic actions mapped to the 8 left-dock stone buttons.</summary>
    public static readonly LevelUiAction[] DockActions =
    [
        LevelUiAction.ToggleWeapon,
        LevelUiAction.Automap,
        LevelUiAction.Pilfer,
        LevelUiAction.StatusBox,
        LevelUiAction.CastSpell,
        LevelUiAction.Logbook,
        LevelUiAction.UseItem,
        LevelUiAction.CampRest,
    ];

    /// <summary>Tooltip descriptions for each of the 8 left-dock stone buttons.</summary>
    public static readonly string[] DockTooltips =
    [
        "Draw / Sheathe Weapon",
        "Local Automap (Right-click: World Map)",
        "Pilfer / Lockpick",
        "Status Summary",
        "Cast Spell (Right-click: Recast Last)",
        "Quest Logbook / Journal",
        "Use Magic Item / Potion",
        "Camp / Rest",
    ];

    private readonly ModernHudLogTracker logTracker = new();
    private Snapshot snap = new()
    {
        LocationLabel = string.Empty,
        PlayerName = string.Empty,
        HeldKeyLabel = string.Empty,
    };

    /// <summary>Gets the active level play state bound to the HUD.</summary>
    public LevelPlayState? Play => snap.Play;
    /// <summary>Gets the live scrolling skull compass texture.</summary>
    public Texture2D? CompassTex => snap.CompassTex;
    /// <summary>Gets the live 40x30 player portrait texture.</summary>
    public Texture2D? PortraitTex => snap.PortraitTex;
    /// <summary>Gets the formatted location and time subtitle shown beneath the compass.</summary>
    public string LocationLabel => snap.LocationLabel;
    /// <summary>Gets the player's first name shown on the bottom-right nameplate.</summary>
    public string PlayerName => snap.PlayerName;
    /// <summary>Gets the active held dungeon key label, or empty if no keys are held.</summary>
    public string HeldKeyLabel => snap.HeldKeyLabel;
    /// <summary>Gets the gem color for the first held dungeon key.</summary>
    public Vec4 HeldKeyColor => snap.HeldKeyColor;
    /// <summary>Gets the normalized 0..1 Fatigue fill ratio.</summary>
    public float FatigueFrac => snap.FatigueFrac;
    /// <summary>Gets the normalized 0..1 Health fill ratio.</summary>
    public float HealthFrac => snap.HealthFrac;
    /// <summary>Gets the normalized 0..1 Spell Points fill ratio.</summary>
    public float SpellFrac => snap.SpellFrac;
    /// <summary>Gets whether the player's class can cast spells.</summary>
    public bool CanCastSpells => snap.CanCastSpells;
    /// <summary>Gets whether the player's weapon is currently drawn.</summary>
    public bool IsWeaponDrawn => snap.IsWeaponDrawn;
    /// <summary>Gets whether the top compass HUD element is visible.</summary>
    public bool CompassVisible => snap.CompassVisible;
    /// <summary>Gets whether the center crosshair should currently render.</summary>
    public bool ShowCrosshair => snap.ShowCrosshair;
    /// <summary>Gets whether a gamepad is the active input device.</summary>
    public bool IsGamepadActive => snap.IsGamepadActive;
    /// <summary>Gets the 2-line auto-fading HUD message log tracker.</summary>
    public ModernHudLogTracker Log => logTracker;

    /// <summary>Refreshes all cached HUD values and dynamic GPU textures from <paramref name="play"/>.</summary>
    public void Update(LevelPlayState play, AppRenderSettings renderSettings, double delta)
    {
        snap.Play = play;
        logTracker.Update(play, renderSettings, delta);

        var session = play.Session;
        var player = session.Player;
        snap.PlayerName = player.Identity.FirstName;
        snap.CanCastSpells = player.Identity.CanCastSpells;
        snap.IsWeaponDrawn = play.Sim.Motor.IsWeaponDrawn;
        snap.CompassVisible = play.RenderHelper.RenderHub.HudRenderer.CompassVisible;
        snap.ShowCrosshair = play.CurrentModal == ActivePlayModal.None && !play.IsFieldResting && !play.IsFading;
        snap.IsGamepadActive = inputActions.Devices.ActiveDevice == InputDeviceKind.Gamepad || uiCursor.IsHiddenByGamepad;

        var maxFat = Math.Max(1, player.Vitals.Derived.Tiers.MaxFatigue);
        snap.FatigueFrac = Math.Clamp(player.Vitals.Fatigue / (float)maxFat, 0f, 1f);
        snap.HealthFrac = Math.Clamp(player.Vitals.Hp / (float)Math.Max(1, player.Vitals.MaxHp), 0f, 1f);
        snap.SpellFrac = Math.Clamp(player.Vitals.Sp / (float)Math.Max(1, player.Vitals.MaxSp), 0f, 1f);

        snap.CompassTex = dynamicSprites.UpdateCompass(play.Sim.Motor.Heading);
        snap.PortraitTex = dynamicSprites.UpdatePortrait(player);
        UpdateLocationLabel(session);
        UpdateHeldKeyLabel(player);
    }

    /// <summary>Clears cached HUD references and transient log state when leaving gameplay.</summary>
    public void Reset()
    {
        logTracker.Reset();
        snap.Play = null;
    }

    private void UpdateLocationLabel(WorldSession session)
    {
        var loc = session.Geography.Location;
        var name = !string.IsNullOrWhiteSpace(loc.LocationName) ? loc.LocationName : "Tamriel";

        if (loc.AreaKind == ArenaAreaKind.Dungeon || !session.Quests.EscapedStartDungeon)
        {
            snap.LocationLabel = !session.Quests.EscapedStartDungeon ? "Imperial Dungeons" : name;
            return;
        }

        var hour24 = session.Clock.Hour;
        var minute = session.Clock.MinuteOfDay % WorldClock.MinutesPerHour;
        var hour12 = hour24 % 12 == 0 ? 12 : hour24 % 12;
        var amPm = hour24 < 12 ? "AM" : "PM";
        snap.LocationLabel = $"{name} - {hour12}:{minute:D2} {amPm}";
    }

    private void UpdateHeldKeyLabel(WorldPlayer player)
    {
        var keys = player.Pack.HeldKeys;
        var firstKey = (byte)0;
        var count = 0;

        for (var i = 0; i < keys.Length; i++)
        {
            if (keys[i] == 0xC5 || keys[i] == 0)
                continue;

            if (firstKey == 0)
                firstKey = keys[i];

            count++;
        }

        if (count == 0)
        {
            snap.HeldKeyLabel = string.Empty;
            return;
        }

        var keyName = ResolveKeyName(firstKey);
        snap.HeldKeyLabel = count > 1 ? $"{keyName} (+{count - 1})" : keyName;
        snap.HeldKeyColor = ResolveKeyColor(firstKey);
    }

    private string ResolveKeyName(byte keyId)
    {
        if (content.IsLoaded)
        {
            var names = content.Catalog.Tables.Items.KeyNames;
            var idx = keyId - 1;

            if ((uint)idx < (uint)names.Length && !string.IsNullOrWhiteSpace(names[idx]))
                return $"{names[idx]} Key";
        }

        return keyId switch
        {
            1 => "Ruby Key",
            2 => "Gold Key",
            3 => "Mithril Key",
            _ => "Dungeon Key",
        };
    }

    private static Vec4 ResolveKeyColor(byte keyId) => keyId switch
    {
        1 => new(0.88f, 0.17f, 0.17f, 1f),
        2 => new(0.95f, 0.78f, 0.18f, 1f),
        3 => new(0.55f, 0.80f, 0.96f, 1f),
        _ => ArenaRetroPalette.GoldText,
    };

    private struct Snapshot
    {
        public LevelPlayState? Play;
        public Texture2D? CompassTex;
        public Texture2D? PortraitTex;
        public string LocationLabel;
        public string PlayerName;
        public string HeldKeyLabel;
        public Vec4 HeldKeyColor;
        public float FatigueFrac;
        public float HealthFrac;
        public float SpellFrac;
        public bool CanCastSpells;
        public bool IsWeaponDrawn;
        public bool CompassVisible;
        public bool ShowCrosshair;
        public bool IsGamepadActive;
    }
}
