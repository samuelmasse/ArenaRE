namespace ArenaRE;

/// <summary>
/// Computes and caches live gameplay HUD snapshot values, active toggle/buff states,
/// quick-menu clock/location, held keys, melee directional pip, and dynamic sprites.
/// </summary>
[App]
public class ModernHudData(
    ArenaRetroDynamicSprites dynamicSprites,
    AppArenaContent content,
    AppModernControls modernControls,
    RootInputActions inputActions,
    RootUiCursor uiCursor)
{
    private readonly ModernHudLogTracker logTracker = new();
    private HudBindState bind;
    private HudCombatState combat;
    private HudTextState text = new()
    {
        LocationName = string.Empty,
        TimeLabel = string.Empty,
        DateLabel = string.Empty,
        PlayerName = string.Empty,
        SpellModeLabel = string.Empty,
        BuffLabel = string.Empty,
    };
    private HudKeyChipState chip = new()
    {
        HeldKeyLabel = string.Empty,
        PilferChipLabel = "PILFER [P]",
        LastPilferPrompt = "P",
    };

    /// <summary>Gets the active level play state bound to the HUD.</summary>
    public LevelPlayState? Play => bind.Play;
    /// <summary>Gets the live scrolling skull compass texture.</summary>
    public Texture2D? CompassTex => bind.CompassTex;
    /// <summary>Gets the live 40x30 player portrait texture.</summary>
    public Texture2D? PortraitTex => bind.PortraitTex;
    /// <summary>Gets the current location name displayed inside the on-demand Quick Menu hub.</summary>
    public string LocationName => text.LocationName;
    /// <summary>Gets the current Tamriel 12-hour clock time displayed inside the on-demand Quick Menu hub.</summary>
    public string TimeLabel => text.TimeLabel;
    /// <summary>Gets the current Tamriel calendar date displayed inside the on-demand Quick Menu hub.</summary>
    public string DateLabel => text.DateLabel;
    /// <summary>Gets the player's first name shown on the bottom-right nameplate.</summary>
    public string PlayerName => text.PlayerName;
    /// <summary>Gets the active held dungeon key label, or empty if no keys are held.</summary>
    public string HeldKeyLabel => chip.HeldKeyLabel;
    /// <summary>Gets the gem color for the first held dungeon key.</summary>
    public Vec4 HeldKeyColor => chip.HeldKeyColor;
    /// <summary>Gets the active targeted spell or wall/floor charge label, or empty if none.</summary>
    public string SpellModeLabel => text.SpellModeLabel;
    /// <summary>Gets the active timed spell buff/condition summary, or empty if none.</summary>
    public string BuffLabel => text.BuffLabel;
    /// <summary>Gets the normalized 0..1 Fatigue fill ratio.</summary>
    public float FatigueFrac => combat.FatigueFrac;
    /// <summary>Gets the normalized 0..1 Health fill ratio.</summary>
    public float HealthFrac => combat.HealthFrac;
    /// <summary>Gets the normalized 0..1 Spell Points fill ratio.</summary>
    public float SpellFrac => combat.SpellFrac;
    /// <summary>Gets whether the player's class can cast spells.</summary>
    public bool CanCastSpells => combat.CanCastSpells;
    /// <summary>Gets whether the player's weapon is currently drawn.</summary>
    public bool IsWeaponDrawn => combat.IsWeaponDrawn;
    /// <summary>Gets whether Thief / Pilfer lockpick mode is currently armed.</summary>
    public bool IsPilferingArmed => combat.IsPilferingArmed;
    /// <summary>Gets the active Pilfer toggle chip text including its live cancel shortcut.</summary>
    public string PilferChipLabel => chip.PilferChipLabel;
    /// <summary>Gets whether any active state/toggle chip should be displayed above the portrait.</summary>
    public bool HasAnyStateChip => combat.IsWeaponDrawn
        || combat.IsPilferingArmed
        || text.SpellModeLabel.Length > 0
        || text.BuffLabel.Length > 0;
    /// <summary>Gets whether the top compass HUD element is visible.</summary>
    public bool CompassVisible => bind.CompassVisible;
    /// <summary>Gets whether the center crosshair should currently render.</summary>
    public bool ShowCrosshair => bind.ShowCrosshair;
    /// <summary>Gets whether the Mount &amp; Blade directional crosshair pip should currently render.</summary>
    public bool ShowMeleePip => bind.ShowCrosshair && combat.HasMeleeDirection;
    /// <summary>Gets the crosshair directional pip pixel offset for the primed melee swing.</summary>
    public Vec2 MeleeDirectionOffset => combat.MeleeDirectionOffset;
    /// <summary>Gets whether a gameplay modal, quick menu, or dialogue overlay is currently layered over the HUD.</summary>
    public bool IsOverlayActive => bind.IsOverlayActive;
    /// <summary>Gets whether floating HUD text channels are temporarily suppressed.</summary>
    public bool SuppressMessages => bind.SuppressMessages;
    /// <summary>Gets whether a gamepad is currently the active input device.</summary>
    public bool IsGamepadActive => text.IsGamepadActive;
    /// <summary>Gets the live frame-synchronized HUD message channels.</summary>
    public ModernHudLogTracker Log => logTracker;

    /// <summary>Refreshes all cached HUD values and dynamic GPU textures from <paramref name="play"/>.</summary>
    public void Update(LevelPlayState play, AppRenderSettings renderSettings, double delta) =>
        Update(play, renderSettings, delta, false, false, false, default);

    /// <summary>Refreshes all cached HUD values and dynamic GPU textures with overlay visibility flags.</summary>
    public void Update(
        LevelPlayState play,
        AppRenderSettings renderSettings,
        double delta,
        bool overlayActive,
        bool suppressMessages) =>
        Update(play, renderSettings, delta, overlayActive, suppressMessages, false, default);

    /// <summary>Refreshes all cached HUD values, dynamic GPU textures, and melee directional pip state.</summary>
    public void Update(
        LevelPlayState play,
        AppRenderSettings renderSettings,
        double delta,
        bool overlayActive,
        bool suppressMessages,
        bool hasMeleeDirection,
        Vec2 meleeDirectionOffset)
    {
        bind.Play = play;
        bind.IsOverlayActive = overlayActive;
        bind.SuppressMessages = suppressMessages;
        combat.HasMeleeDirection = hasMeleeDirection;
        combat.MeleeDirectionOffset = meleeDirectionOffset;

        if (!suppressMessages)
            logTracker.Update(play, renderSettings);

        var session = play.Session;
        var player = session.Player;
        text.PlayerName = player.Identity.FirstName;
        combat.CanCastSpells = player.Identity.CanCastSpells;
        combat.IsWeaponDrawn = play.Sim.Motor.IsWeaponDrawn;
        combat.IsPilferingArmed = play.Sim.Doors.IsPilferingArmed;
        bind.CompassVisible = play.RenderHelper.RenderHub.HudRenderer.CompassVisible;
        bind.ShowCrosshair = !overlayActive
            && play.CurrentModal == ActivePlayModal.None
            && !play.IsFieldResting
            && !play.IsFading;
        text.IsGamepadActive = inputActions.Devices.ActiveDevice == InputDeviceKind.Gamepad || uiCursor.IsHiddenByGamepad;
        UpdatePilferChipLabel();

        var maxFat = Math.Max(1, player.Vitals.Derived.Tiers.MaxFatigue);
        combat.FatigueFrac = Math.Clamp(player.Vitals.Fatigue / (float)maxFat, 0f, 1f);
        combat.HealthFrac = Math.Clamp(player.Vitals.Hp / (float)Math.Max(1, player.Vitals.MaxHp), 0f, 1f);
        combat.SpellFrac = Math.Clamp(player.Vitals.Sp / (float)Math.Max(1, player.Vitals.MaxSp), 0f, 1f);

        bind.CompassTex = dynamicSprites.UpdateCompass(play.Sim.Motor.Heading);
        bind.PortraitTex = dynamicSprites.UpdatePortrait(player);
        UpdateLocationAndClock(session);
        UpdateHeldKeyLabel(player);
        UpdateSpellAndBuffLabels(play, player);
    }

    /// <summary>Clears cached HUD references and transient log state when leaving gameplay.</summary>
    public void Reset()
    {
        logTracker.Reset();
        bind.Play = null;
    }

    private void UpdateLocationAndClock(WorldSession session)
    {
        var loc = session.Geography.Location;
        var name = !string.IsNullOrWhiteSpace(loc.LocationName) ? loc.LocationName : "Tamriel";
        text.LocationName = !session.Quests.EscapedStartDungeon ? "Imperial Dungeons" : name;

        var clock = session.Clock;
        var amPm = clock.Hour < 12 ? "AM" : "PM";
        text.TimeLabel = $"{clock.Hour12}:{clock.Minute:D2} {amPm}";

        if (content.IsLoaded)
        {
            var cal = content.Catalog.Calendar;
            var day = clock.Day + 1;
            var weekday = cal.WeekdayNames[day % cal.WeekdayNames.Count];
            var month = cal.MonthNames[Math.Clamp(clock.Month, 0, cal.MonthNames.Count - 1)];
            var ord = day is >= 11 and <= 13 ? "th" : (day % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
            text.DateLabel = $"{weekday}, {day}{ord} {month}, 3E {clock.Year}";
        }
        else
        {
            text.DateLabel = $"Day {clock.Day + 1}, 3E {clock.Year}";
        }
    }

    private void UpdatePilferChipLabel()
    {
        var fallback = text.IsGamepadActive ? "L3" : "P";
        var prompt = modernControls.FormatPrompt(modernControls.Pilfer.Id, text.IsGamepadActive, fallback);

        if (string.Equals(prompt, chip.LastPilferPrompt, StringComparison.Ordinal))
            return;

        chip.LastPilferPrompt = prompt;
        chip.PilferChipLabel = prompt.Length > 0 ? $"PILFER [{prompt}]" : "PILFER";
    }

    private void UpdateSpellAndBuffLabels(LevelPlayState play, WorldPlayer player)
    {
        var magic = play.Sim.Magic;

        if (magic.HasPendingCast)
            text.SpellModeLabel = "CAST READY";
        else if (magic.WallSpellCount > 0)
            text.SpellModeLabel = $"WALL +{magic.WallSpellCount}";
        else if (magic.WallSpellCount < 0)
            text.SpellModeLabel = $"PASSWALL {-magic.WallSpellCount}";
        else if (magic.FloorSpellCount > 0)
            text.SpellModeLabel = $"FLOOR +{magic.FloorSpellCount}";
        else if (magic.FloorSpellCount < 0)
            text.SpellModeLabel = $"PIT {-magic.FloorSpellCount}";
        else text.SpellModeLabel = string.Empty;

        var timed = player.Status.TimedSpellFlags;

        if ((timed & LevelSoundRules.TimedSpellFlagSilenced) != 0)
            text.BuffLabel = "SILENCED";
        else if ((timed & LevelSoundRules.TimedSpellFlagLevitate) != 0)
            text.BuffLabel = "LEVITATE";
        else if ((timed & LevelSoundRules.TimedSpellFlagInvisible) != 0)
            text.BuffLabel = "INVISIBLE";
        else if ((timed & LevelLightConstants.TimedSpellFlagLight) != 0)
            text.BuffLabel = "LIGHT";
        else text.BuffLabel = string.Empty;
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
            chip.HeldKeyLabel = string.Empty;
            return;
        }

        var keyName = ResolveKeyName(firstKey);
        chip.HeldKeyLabel = count > 1 ? $"{keyName} (+{count - 1})" : keyName;
        chip.HeldKeyColor = ResolveKeyColor(firstKey);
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

    private struct HudBindState
    {
        public LevelPlayState? Play;
        public Texture2D? CompassTex;
        public Texture2D? PortraitTex;
        public bool CompassVisible;
        public bool ShowCrosshair;
        public bool IsOverlayActive;
        public bool SuppressMessages;
    }

    private struct HudCombatState
    {
        public float FatigueFrac;
        public float HealthFrac;
        public float SpellFrac;
        public bool CanCastSpells;
        public bool IsWeaponDrawn;
        public bool IsPilferingArmed;
        public bool HasMeleeDirection;
        public Vec2 MeleeDirectionOffset;
    }

    private struct HudTextState
    {
        public string LocationName;
        public string TimeLabel;
        public string DateLabel;
        public string PlayerName;
        public string SpellModeLabel;
        public string BuffLabel;
        public bool IsGamepadActive;
    }

    private struct HudKeyChipState
    {
        public string HeldKeyLabel;
        public Vec4 HeldKeyColor;
        public string PilferChipLabel;
        public string LastPilferPrompt;
    }
}
