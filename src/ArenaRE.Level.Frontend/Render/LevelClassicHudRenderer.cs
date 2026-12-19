namespace ArenaRE;

/// <summary>
/// Level-scoped classic 320x200 HUD and first-person foreground renderer facade coordinating
/// weapon/hand overlays, held keys, compass, spell counters, bottom panel, vitals bars, portrait, banners, and cursor.
/// </summary>
[Level]
public class LevelClassicHudRenderer(
    LevelHudState state,
    LevelHudFirstPersonRenderer firstPerson,
    LevelHudPanelRenderer panel,
    LevelHudBannerRenderer banners)
{
    /// <summary>Top Y coordinate (147) of the bottom HUD panel and exclusive bottom clip for viewport sprites.</summary>
    public const int HudTopY = 147;

    /// <summary>Starting weapon frame index for draw/sheathe transitions (30).</summary>
    public const int WeaponFrameDrawStart = 30;

    /// <summary>Ready weapon frame index when fully drawn (32).</summary>
    public const int WeaponFrameReady = 32;

    /// <summary>Horizontal screen origin for the horizontally mirrored right spell-casting hand (159).</summary>
    public const int CastHandsMirrorX = 159;

    /// <summary>Top HUD gold banner Y coordinate (20, directly below the compass).</summary>
    public const int TopBannerY = 20;

    /// <summary>Bottom effect-message Y coordinate (135, immediately above the HUD panel).</summary>
    public const int BottomEffectMessageY = (HudTopY - 1) - 11;

    /// <summary>Clickable HUD hit rectangle for the character portrait and character sheet button.</summary>
    public static readonly Box2i PortraitButtonRect = new(new(14, 166), new(53, 195));

    /// <summary>Clickable HUD hit rectangle for the weapon draw/sheathe button.</summary>
    public static readonly Box2i WeaponButtonRect = new(new(91, 153), new(115, 171));

    /// <summary>Clickable HUD hit rectangle for the automap / world map button.</summary>
    public static readonly Box2i MapButtonRect = new(new(117, 153), new(141, 171));

    /// <summary>Clickable HUD hit rectangle for the thief / pilfer / lockpick button.</summary>
    public static readonly Box2i ThiefButtonRect = new(new(143, 153), new(167, 171));

    /// <summary>Clickable HUD hit rectangle for the status summary button.</summary>
    public static readonly Box2i StatusButtonRect = new(new(169, 153), new(193, 171));

    /// <summary>Clickable HUD hit rectangle for the cast spell button.</summary>
    public static readonly Box2i SpellButtonRect = new(new(91, 177), new(115, 195));

    /// <summary>Clickable HUD hit rectangle for the logbook button.</summary>
    public static readonly Box2i LogbookButtonRect = new(new(117, 177), new(141, 195));

    /// <summary>Clickable HUD hit rectangle for the use-item button.</summary>
    public static readonly Box2i UseItemButtonRect = new(new(143, 177), new(167, 195));

    /// <summary>Clickable HUD hit rectangle for the camp / rest button.</summary>
    public static readonly Box2i CampButtonRect = new(new(169, 177), new(193, 195));

    /// <summary>Gets the current weapon draw, sheathe, or swing frame index.</summary>
    public int WeaponFrame => state.Display.ExplicitDosWeaponFrame ?? state.Weapon.WeaponFrame;

    /// <summary>Gets the vertical raise or sheathe transition offset in pixels.</summary>
    public int WeaponRaiseOffset => firstPerson.WeaponRaiseOffset;

    /// <summary>Gets the remaining animation frames for the active dual spell-casting hand overlay.</summary>
    public int SpellCastAnimTicks => state.SpellHands.SpellCastAnimTicks;

    /// <summary>Returns whether the upcoming render call for the current tick will still draw spell-casting hands.</summary>
    public bool WillDrawSpellCastHandsThisTick =>
        state.SpellHands.SpellCastAnimTicks > 1 || (state.SpellHands.SpellCastAnimTicks == 1 && state.Weapon.HoldFirstFrame);

    /// <summary>Gets the active elemental spell-casting hand index (0..4).</summary>
    public int SpellCastElement => state.SpellHands.SpellCastElement;

    /// <summary>Gets or sets whether field rest freezes LowHp portrait backdrop recovery.</summary>
    public bool FreezePortraitRecovery
    {
        get => state.Display.FreezePortraitRecovery;
        set => state.Display.FreezePortraitRecovery = value;
    }

    /// <summary>Gets or sets whether the top compass overlay is visible.</summary>
    public bool CompassVisible
    {
        get => state.Display.CompassVisible;
        set => state.Display.CompassVisible = value;
    }

    /// <summary>Gets or sets an explicit weapon frame override for frame-exact combat stepping.</summary>
    public int? ExplicitDosWeaponFrame
    {
        get => state.Display.ExplicitDosWeaponFrame;
        set => state.Display.ExplicitDosWeaponFrame = value;
    }

    /// <summary>Gets or sets remaining bow reload cooldown ticks during which the bow sprite is hidden.</summary>
    public int BowReloadTicks
    {
        get => state.Weapon.BowReloadTicks;
        set => state.Weapon.BowReloadTicks = Math.Max(0, value);
    }

    /// <summary>Resolves the highest-priority portrait overlay condition for <paramref name="player"/>.</summary>
    public static HudPortraitStatus ResolvePortraitStatus(WorldPlayer player) =>
        LevelHudPortraitRules.ResolvePortraitStatus(player);

    /// <summary>Maps <paramref name="status"/> to its classic <c>STATUS.CIF</c> frame index (0..4).</summary>
    public static int ResolveStatusCifFrameIndex(HudPortraitStatus status) =>
        LevelHudPortraitRules.ResolveStatusCifFrameIndex(status);

    /// <summary>Returns equipped gauntlet armor kind (0=Plate, 1=Chain, 2=Leather), or -1 if bare-handed.</summary>
    public static int GetEquippedGauntletKind(WorldPlayer player) =>
        LevelHudPortraitRules.GetEquippedGauntletKind(player);

    /// <summary>Starts the dual first-person spell-casting hand animation using the default magic element (4).</summary>
    public void TriggerSpellCastAnim() => firstPerson.TriggerSpellCastAnim(4);

    /// <summary>Starts the dual first-person spell-casting hand animation for <paramref name="elementIndex"/>.</summary>
    public void TriggerSpellCastAnim(int elementIndex) => firstPerson.TriggerSpellCastAnim(elementIndex);

    /// <summary>Advances weapon draw/sheathe, bow reload, and spell-casting hand animations by one tick.</summary>
    public void StepAnimationTick() => firstPerson.StepAnimationTick();

    /// <summary>Draws the bottom HUD panel, vitals bars (HP/Fatigue/SP), and character portrait and name.</summary>
    public void DrawHudPanelAndBars(ClassicFramebuffer framebuffer) => panel.DrawHudPanelAndBars(framebuffer);

    /// <summary>Draws the sword mouse cursor at <paramref name="cursorPos"/> onto <paramref name="framebuffer"/>.</summary>
    public void DrawCursorOverlay(ClassicFramebuffer framebuffer, Vec2i cursorPos) =>
        panel.DrawCursorOverlay(framebuffer, cursorPos, -1);

    /// <summary>Draws the classic viewport arrow or sword mouse cursor at <paramref name="cursorPos"/>.</summary>
    public void DrawCursorOverlay(ClassicFramebuffer framebuffer, Vec2i cursorPos, int viewportCursorRegion) =>
        panel.DrawCursorOverlay(framebuffer, cursorPos, viewportCursorRegion);

    /// <summary>Draws all classic HUD layers with default options and sword cursor.</summary>
    public void RenderHud(ClassicFramebuffer framebuffer, Vec2i cursorPos, bool drawLiveOverlays) =>
        RenderHud(framebuffer, cursorPos, drawLiveOverlays, -1, HudRenderOptions.Full);

    /// <summary>Draws all classic HUD layers with an explicit viewport cursor region.</summary>
    public void RenderHud(ClassicFramebuffer framebuffer, Vec2i cursorPos, bool drawLiveOverlays, int viewportCursorRegion) =>
        RenderHud(framebuffer, cursorPos, drawLiveOverlays, viewportCursorRegion, HudRenderOptions.Full);

    /// <summary>Draws first-person overlays, held keys, compass, spell counters, bottom panel, banners, and cursor.</summary>
    public void RenderHud(
        ClassicFramebuffer framebuffer,
        Vec2i cursorPos,
        bool drawLiveOverlays,
        int viewportCursorRegion,
        HudRenderOptions options)
    {
        firstPerson.DrawFirstPersonOverlay(framebuffer, drawLiveOverlays);
        banners.DrawHeldKeys(framebuffer);

        if (drawLiveOverlays)
        {
            if (state.Display.CompassVisible && options.DrawCompass)
                banners.DrawCompass(framebuffer);

            banners.DrawSpellCounters(framebuffer);
        }

        if (options.DrawPanelAndBars)
            panel.DrawHudPanelAndBars(framebuffer);

        banners.DrawHudMessage(framebuffer);
        banners.DrawLevelText(framebuffer);

        if (drawLiveOverlays)
        {
            banners.DrawEffectMessage(framebuffer, options.PrePhysicsCameraTile);

            if (options.DrawCursor)
                panel.DrawCursorOverlay(framebuffer, cursorPos, viewportCursorRegion);
        }
    }

    /// <summary>Draws read-only HUD foreground elements (weapon, keys, compass, banners, notice) for Modern overlay compositing.</summary>
    public void DrawModernForegroundOverlay(
        ClassicFramebuffer target,
        bool drawLiveOverlays,
        bool drawWeapon,
        Vec2i? prePhysicsCameraTile,
        int compassHeadingSteps,
        string noticeText)
    {
        if (drawWeapon)
            firstPerson.DrawFirstPersonOverlayReadOnly(target, drawLiveOverlays);

        banners.DrawHeldKeys(target);

        if (drawLiveOverlays)
        {
            if (state.Display.CompassVisible)
                banners.DrawCompass(target, compassHeadingSteps);

            banners.DrawSpellCounters(target);
        }

        banners.DrawHudMessage(target);
        banners.DrawLevelText(target);

        if (drawLiveOverlays)
            banners.DrawEffectMessage(target, prePhysicsCameraTile);

        if (!string.IsNullOrEmpty(noticeText))
            banners.DrawNoticeBanner(target, noticeText);
    }

    /// <summary>Draws only first-person weapon and spell-casting hands for full-height Modern UI compositing.</summary>
    public void DrawModernWeaponOnly(ClassicFramebuffer target, bool drawLiveOverlays) =>
        firstPerson.DrawFirstPersonOverlayReadOnly(target, drawLiveOverlays);

    /// <summary>Draws only the centered renderer-mode toggle notice banner onto <paramref name="target"/>.</summary>
    public void DrawNoticeBanner(ClassicFramebuffer target, string noticeText) =>
        banners.DrawNoticeBanner(target, noticeText);

    /// <summary>Draws only the centered active rest-progress banner onto <paramref name="target"/>.</summary>
    public void DrawRestBanner(ClassicFramebuffer target, string bannerText) =>
        banners.DrawRestBanner(target, bannerText);
}
