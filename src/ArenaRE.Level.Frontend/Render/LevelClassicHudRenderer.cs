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
    public static readonly Box2i PortraitButtonRect = new(new(15, 166), new(53, 194));

    /// <summary>Clickable HUD hit rectangle for the weapon draw/sheathe button.</summary>
    public static readonly Box2i WeaponButtonRect = new(new(91, 153), new(114, 170));

    /// <summary>Clickable HUD hit rectangle for the automap / world map button.</summary>
    public static readonly Box2i MapButtonRect = new(new(120, 153), new(143, 170));

    /// <summary>Clickable HUD hit rectangle for the thief / pilfer / lockpick button.</summary>
    public static readonly Box2i ThiefButtonRect = new(new(148, 153), new(172, 170));

    /// <summary>Clickable HUD hit rectangle for the status summary button.</summary>
    public static readonly Box2i StatusButtonRect = new(new(178, 153), new(202, 170));

    /// <summary>Clickable HUD hit rectangle for the cast spell button.</summary>
    public static readonly Box2i SpellButtonRect = new(new(91, 177), new(114, 195));

    /// <summary>Clickable HUD hit rectangle for the logbook button.</summary>
    public static readonly Box2i LogbookButtonRect = new(new(120, 177), new(143, 195));

    /// <summary>Clickable HUD hit rectangle for the use-item button.</summary>
    public static readonly Box2i UseItemButtonRect = new(new(148, 177), new(172, 195));

    /// <summary>Clickable HUD hit rectangle for the camp / rest button.</summary>
    public static readonly Box2i CampButtonRect = new(new(178, 177), new(202, 195));

    /// <summary>Gets the current weapon draw, sheathe, or swing frame index.</summary>
    public int WeaponFrame => state.Display.ExplicitDosWeaponFrame ?? state.Weapon.WeaponFrame;

    /// <summary>Gets the vertical raise or sheathe transition offset in pixels.</summary>
    public int WeaponRaiseOffset => firstPerson.WeaponRaiseOffset;

    /// <summary>Gets the remaining animation frames for the active dual spell-casting hand overlay.</summary>
    public int SpellCastAnimTicks => state.SpellHands.SpellCastAnimTicks;

    /// <summary>Returns whether the upcoming render call for the current tick will still draw spell-casting hands.</summary>
    public bool WillDrawSpellCastHandsThisTick => state.SpellHands.SpellCastAnimTicks > 1;

    /// <summary>Gets the active elemental spell-casting hand index (0..4).</summary>
    public int SpellCastElement => state.SpellHands.SpellCastElement;

    /// <summary>Gets the upcoming frame index for the active dual spell-casting hand overlay.</summary>
    public int SpellCastFrame => state.SpellHands.SpellCastFrame;

    /// <summary>Gets whether field rest is actively holding the portrait backdrop on the LowHp frame.</summary>
    public bool IsPortraitFrozenAtLowHp =>
        state.Display.FreezePortraitRecovery && state.Display.LastDrawnPortraitStatus == HudPortraitStatus.LowHp;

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

    /// <summary>
    /// Gets or sets an explicit base weapon type override (or -1 for unarmed) while <see cref="ExplicitDosWeaponFrame"/> is active.
    /// </summary>
    public int? ExplicitDosWeaponType
    {
        get => state.Display.ExplicitDosWeaponType;
        set => state.Display.ExplicitDosWeaponType = value;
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

    /// <summary>Draws only the vertical HP, Fatigue, and Spell Points status bars onto the bottom HUD panel.</summary>
    public void DrawStatusBars(ClassicFramebuffer framebuffer) => panel.DrawStatusBars(framebuffer);

    /// <summary>Copies the vertical HP, Fatigue, and Spell Points status bar pixels from a rendered world-HUD buffer.</summary>
    public void CopyStatusBarsFrom(ClassicFramebuffer framebuffer, ReadOnlySpan<byte> sourcePixels) =>
        panel.CopyStatusBarsFrom(framebuffer, sourcePixels);

    /// <summary>Draws held dungeon keys along the top-left viewport border.</summary>
    public void DrawHeldKeys(ClassicFramebuffer framebuffer) => banners.DrawHeldKeys(framebuffer);

    /// <summary>Draws active escort and quest companion portraits along the classic viewport corners.</summary>
    public void DrawPartyFaces(ClassicFramebuffer framebuffer) => banners.DrawPartyFaces(framebuffer);

    /// <summary>Draws the classic heading compass overlay onto <paramref name="framebuffer"/> when visible.</summary>
    public void DrawCompassIfVisible(ClassicFramebuffer framebuffer)
    {
        if (state.Display.CompassVisible)
            banners.DrawCompass(framebuffer);
    }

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

        if (options.DrawPartyFaces)
            banners.DrawPartyFaces(framebuffer);

        banners.DrawLevelText(framebuffer);

        if (drawLiveOverlays)
        {
            if (state.Display.CompassVisible && options.DrawCompass)
                banners.DrawCompass(framebuffer);

            banners.DrawSpellCounters(framebuffer);
        }

        if (options.DrawPanelAndBars)
            panel.DrawHudPanelAndBars(framebuffer);

        if (options.DrawHudMessage)
            banners.DrawHudMessage(framebuffer);

        if (drawLiveOverlays)
        {
            if (options.DrawEffectMessage)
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
        banners.DrawPartyFaces(target);

        if (drawLiveOverlays)
        {
            if (state.Display.CompassVisible && compassHeadingSteps >= 0)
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

    /// <summary>Draws the active first-person weapon or hand sprite onto <paramref name="target"/> without stepping animations.</summary>
    public void DrawFirstPersonWeaponReadOnly(ClassicFramebuffer target) =>
        firstPerson.DrawFirstPersonOverlayReadOnly(target, true);

    /// <summary>Draws only the centered renderer-mode toggle notice banner onto <paramref name="target"/>.</summary>
    public void DrawNoticeBanner(ClassicFramebuffer target, string noticeText) =>
        banners.DrawNoticeBanner(target, noticeText);

    /// <summary>Draws only the centered active rest-progress banner onto <paramref name="target"/>.</summary>
    public void DrawRestBanner(ClassicFramebuffer target, string bannerText) =>
        banners.DrawRestBanner(target, bannerText);

    /// <summary>Draws only the top-banner HUD message onto <paramref name="target"/>.</summary>
    public void DrawHudMessage(ClassicFramebuffer target) =>
        banners.DrawHudMessage(target);

    /// <summary>Draws only the gold floor-trigger level text onto <paramref name="target"/>.</summary>
    public void DrawLevelText(ClassicFramebuffer target) =>
        banners.DrawLevelText(target);

    /// <summary>Draws only the bottom-viewport status effect message onto <paramref name="target"/>.</summary>
    public void DrawEffectMessage(ClassicFramebuffer target, Vec2i? prePhysicsCameraTile) =>
        banners.DrawEffectMessage(target, prePhysicsCameraTile);

    /// <summary>Draws the active first-person weapon or spell-casting hands onto <paramref name="target"/>.</summary>
    public void DrawFirstPersonOverlay(ClassicFramebuffer target) => firstPerson.DrawFirstPersonOverlay(target, true);

    /// <summary>Draws pre-menu HUD viewport overlays (weapon/spell hands, held keys, spell counters, banners, and level text).</summary>
    public void DrawPreMenuOverlays(ClassicFramebuffer target) => DrawPreMenuOverlays(target, true, true);

    /// <summary>Draws pre-menu HUD viewport overlays with optional top HUD banner and weapon deferral for HUD-bar clicks.</summary>
    public void DrawPreMenuOverlays(ClassicFramebuffer target, bool drawHudMessage, bool drawFirstPerson)
    {
        if (drawFirstPerson)
            firstPerson.DrawFirstPersonOverlay(target, true);

        banners.DrawHeldKeys(target);
        banners.DrawSpellCounters(target);

        if (drawHudMessage)
        {
            banners.DrawHudMessage(target);
            banners.DrawLevelText(target);
        }
    }

    /// <summary>Draws post-menu HUD viewport overlays (party faces, compass, and optional bottom status effect message).</summary>
    public void DrawPostMenuOverlays(ClassicFramebuffer target, Vec2i? prePhysicsCameraTile) =>
        DrawPostMenuOverlays(target, prePhysicsCameraTile, true, true);

    /// <summary>Draws post-menu HUD viewport overlays (party faces, compass, and conditionally bottom status effect message).</summary>
    public void DrawPostMenuOverlays(ClassicFramebuffer target, Vec2i? prePhysicsCameraTile, bool drawEffectMessage) =>
        DrawPostMenuOverlays(target, prePhysicsCameraTile, drawEffectMessage, true);

    /// <summary>Draws post-menu HUD viewport overlays with explicit toggles for effect message and compass visibility.</summary>
    public void DrawPostMenuOverlays(
        ClassicFramebuffer target,
        Vec2i? prePhysicsCameraTile,
        bool drawEffectMessage,
        bool drawCompass)
    {
        banners.DrawPartyFaces(target);

        if (drawCompass && state.Display.CompassVisible)
            banners.DrawCompass(target);

        if (drawEffectMessage)
            banners.DrawEffectMessage(target, prePhysicsCameraTile);
    }
}
