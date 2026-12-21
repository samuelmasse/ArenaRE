namespace ArenaRE;

/// <summary>Renders held keys, compass, wall/floor spell charge counters, top HUD banners, level text, and effect messages.</summary>
[Level]
public class LevelHudBannerRenderer(
    AppArenaContent content,
    AppAssetCache assets,
    AppUiToolkit ui,
    WorldSession session,
    LevelPlayerMotor motor,
    LevelMagicSystem magic,
    LevelTextureBank textures)
{
    private const int SpellCounterShadowX = 190;
    private const int SpellCounterMainX = 189;
    private const int SpellCounterY = 2;
    private const int LevelTextLineStepY = 10;
    private const int MaxPartyFaceSlots = 8;
    private const byte PartyFaceFemaleFlag = 0x80;
    private const byte PartyFaceIndexMask = 0x7F;
    private static readonly Vec2i[] PartyFaceCoords =
    [
        new(5, 5), new(280, 5), new(5, 110), new(280, 110),
        new(45, 5), new(240, 5), new(45, 110), new(240, 110),
    ];

    /// <summary>Draws held dungeon keys along the top-left viewport edge.</summary>
    public void DrawHeldKeys(ClassicFramebuffer framebuffer)
    {
        var keys = session.Player.Pack.HeldKeys;
        var keysCif = assets.TryGetCif("KEYS.CIF");

        if (keysCif == null || keysCif.Frames.Count == 0)
            return;

        var slot = 0;

        for (var i = 0; i < keys.Length; i++)
        {
            if (keys[i] == 0xC5 || keys[i] == 0)
                continue;

            var frameIdx = (keys[i] - 1) % keysCif.Frames.Count;
            framebuffer.DrawCifFrame(keysCif, frameIdx, new(8, 16 + slot * 10), true);
            slot++;
        }
    }

    /// <summary>Draws active escort and quest companion portraits along the classic viewport corners.</summary>
    public void DrawPartyFaces(ClassicFramebuffer framebuffer)
    {
        var faces = session.Quests.Slots.ActiveFaces;
        var end = Math.Min(1 + MaxPartyFaceSlots, faces.Length);
        var drawn = 0;

        for (var i = 1; i < end && drawn < PartyFaceCoords.Length; i++)
        {
            var rawFace = faces[i];

            if (rawFace == QuestRules.NoQuestItem)
                continue;

            var isFemale = (rawFace & PartyFaceFemaleFlag) != 0;
            var faceNum = rawFace & PartyFaceIndexMask;
            var tens = faceNum / 10;
            var frameIdx = faceNum % 10;
            var cifName = isFemale ? $"FACESF0{tens}.CIF" : $"FACES0{tens}.CIF";
            var cif = assets.TryGetCif(cifName);

            if (cif != null && (uint)frameIdx < (uint)cif.Frames.Count)
                framebuffer.DrawCifFrame(cif, frameIdx, PartyFaceCoords[drawn], true);

            drawn++;
        }
    }

    /// <summary>Draws the top-center scrolling compass ribbon and ornate brass compass frame.</summary>
    public void DrawCompass(ClassicFramebuffer framebuffer) => DrawCompass(framebuffer, motor.Heading);

    /// <summary>Draws the top-center scrolling compass ribbon for <paramref name="headingSteps"/> and brass frame.</summary>
    public void DrawCompass(ClassicFramebuffer framebuffer, int headingSteps)
    {
        var slider = textures.CompassSlider;

        if (slider != null && slider.Size.X >= 32 && slider.Size.Y >= 7)
        {
            var srcX = ((headingSteps + 0xE0) & 0x1FF) >> 1;
            var pixels = framebuffer.Pixels;

            for (var row = 0; row < 7; row++)
            {
                var dstOff = (7 + row) * ClassicFramebuffer.Width + 144;
                var srcOff = row * slider.Size.X;

                for (var col = 0; col < 32; col++)
                {
                    var sx = (srcX + col) % slider.Size.X;
                    pixels[dstOff + col] = slider.Pixels[srcOff + sx];
                }
            }
        }

        if (textures.CompassFrame != null)
            framebuffer.DrawImageAt(textures.CompassFrame, new(141, 0), true);
    }

    /// <summary>Draws remaining Create/Destroy Wall or Floor charges right of the compass.</summary>
    public void DrawSpellCounters(ClassicFramebuffer framebuffer)
    {
        var wallCount = magic.WallSpellCount;
        var floorCount = magic.FloorSpellCount;

        if (wallCount == 0 && floorCount == 0)
            return;

        var font = ui.ArenaFont ?? ui.TeenyFont;

        if (font == null)
            return;

        var formats = content.Catalog.Tables.Domains.Media.Renderer.HudFormats;
        string fmt;
        int absCount;

        if (wallCount != 0)
        {
            absCount = Math.Abs(wallCount);
            fmt = wallCount > 0 ? formats.CreateWalls : formats.DestroyWalls;
        }
        else
        {
            absCount = Math.Abs(floorCount);
            fmt = floorCount > 0 ? formats.CreateFloor : formats.DestroyFloor;
        }

        var label = LevelHudPortraitRules.FormatCountString(fmt, absCount);
        framebuffer.DrawText(font, label, new(SpellCounterShadowX, SpellCounterY), 0x70);
        framebuffer.DrawText(font, label, new(SpellCounterMainX, SpellCounterY), 0x9F);
    }

    /// <summary>Draws the top gold HUD notification banner below the compass.</summary>
    public void DrawHudMessage(ClassicFramebuffer framebuffer)
    {
        var msg = motor.Messages.HudMessage;
        var font = ui.ArenaFont;

        if (string.IsNullOrEmpty(msg) || font == null)
            return;

        var lines = ClassicFramebuffer.WrapText(font, msg, 264);
        var lineStep = font.Height + 1;

        for (var i = 0; i < lines.Count; i++)
        {
            var y = LevelClassicHudRenderer.TopBannerY + i * lineStep;

            if (y + font.Height > LevelClassicHudRenderer.HudTopY - 2)
                break;

            framebuffer.DrawTextCentered(font, lines[i], 160, y, 0x70);
            framebuffer.DrawTextCentered(font, lines[i], 161, y, 0x9F);
        }
    }

    /// <summary>Draws bottom-viewport floor or trigger text in bright gold with drop shadow.</summary>
    public void DrawLevelText(ClassicFramebuffer framebuffer)
    {
        var text = motor.Messages.LevelText;
        var font = ui.ArenaFont;

        if (string.IsNullOrEmpty(text) || font == null)
            return;

        var rawLines = text.Replace("\r\n", "\r").Replace('\n', '\r').Split('\r');

        if (rawLines.Length == 0)
            return;

        var fallbackY = Math.Max(0, (LevelClassicHudRenderer.HudTopY - 1) - rawLines.Length * LevelTextLineStepY);
        var startY = motor.Messages.LevelTextFixedStartY ?? fallbackY;

        for (var i = 0; i < rawLines.Length; i++)
        {
            var y = startY + i * LevelTextLineStepY;

            if (y + font.Height > LevelClassicHudRenderer.HudTopY)
                break;

            if (rawLines[i].Length == 0)
                continue;

            framebuffer.DrawTextCentered(font, rawLines[i], 160, y, 0x70);
            framebuffer.DrawTextCentered(font, rawLines[i], 161, y, 0xF0);
        }
    }

    /// <summary>Draws transient spell or status effect message above the HUD panel.</summary>
    public void DrawEffectMessage(ClassicFramebuffer framebuffer, Vec2i? prePhysicsCameraTile)
    {
        var effectTile = prePhysicsCameraTile ?? new Vec2i(motor.CameraPosition.X >> 7, motor.CameraPosition.Y >> 7);

        if (motor.Messages.WillLevelTextSuppressEffectMessage(effectTile))
            return;

        var effectMsg = motor.Messages.EffectMessage;

        if (string.IsNullOrEmpty(effectMsg))
            effectMsg = magic.LastEffectMessage;

        var font = ui.ArenaFont;

        if (string.IsNullOrEmpty(effectMsg) || font == null)
            return;

        framebuffer.DrawTextCentered(font, effectMsg, 160, LevelClassicHudRenderer.BottomEffectMessageY, 0xFD);
        framebuffer.DrawTextCentered(font, effectMsg, 161, LevelClassicHudRenderer.BottomEffectMessageY, 0xFC);
    }

    /// <summary>Draws a centered renderer-toggle banner near the top of the 3D viewport.</summary>
    public void DrawNoticeBanner(ClassicFramebuffer framebuffer, string noticeText)
    {
        var font = ui.ArenaFont ?? ui.TeenyFont;

        if (string.IsNullOrEmpty(noticeText) || font == null)
            return;

        const int y = LevelClassicHudRenderer.TopBannerY + 12;
        framebuffer.DrawTextCentered(font, noticeText, 160, y + 1, 0x70);
        framebuffer.DrawTextCentered(font, noticeText, 161, y, 0xF0);
    }

    /// <summary>Draws the centered active rest-progress banner (<c>FontA</c>, y=20, color <c>0x3E</c>) for Modern compositing.</summary>
    public void DrawRestBanner(ClassicFramebuffer framebuffer, string bannerText)
    {
        if (!string.IsNullOrEmpty(bannerText) && ui.FontA != null)
            framebuffer.DrawTextCentered(ui.FontA, bannerText, ClassicFramebuffer.Width / 2, 20, 0x3E);
    }
}
