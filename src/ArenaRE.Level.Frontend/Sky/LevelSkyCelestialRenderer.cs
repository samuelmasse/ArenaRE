namespace ArenaRE;

/// <summary>Loads celestial sprite assets and draws stars, the solar disc, and Masser and Secunda lunar phases.</summary>
[Level]
public class LevelSkyCelestialRenderer(
    AppArenaContent content,
    AppAssetCache assets,
    WorldSession session,
    LevelSkyState state,
    LevelSkyProjection projection,
    LevelSkyStarRenderer stars)
{
    /// <summary>Loads celestial sprites on first use.</summary>
    public void EnsureSkyGraphicsLoaded()
    {
        if (!state.Celestials.SkyGraphicsLoaded)
            LoadSkyGraphics();
    }

    /// <summary>Loads sun, moons, lightning bolts, star images, normal light table, and initializes the starfield.</summary>
    public void LoadSkyGraphics()
    {
        state.Moons.MoonPhaseDay = 0xFF;

        if (content.IsLoaded)
            LoadCatalogSkyAssets();

        stars.BuildStarField(state.Geo.AreaStarSeed);
        state.Celestials.SkyGraphicsLoaded = true;
    }

    /// <summary>Draws stars, sun during daytime, and both moons during clear weather.</summary>
    public bool DrawCelestialBodies(ClassicFramebuffer fb, int horizonY)
    {
        if (session.Geography.Weather.ActiveWeatherCode != WorldGeography.WeatherClear)
            return true;

        EnsureSkyGraphicsLoaded();

        if (!stars.DrawStarField(fb, horizonY))
            return false;

        var skyTime = (ushort)Math.Clamp(session.Clock.SkyTime, 0, 1023);

        if (skyTime >= LevelSkyConstants.SunriseSkyTime && skyTime < LevelSkyConstants.SunsetSkyTime)
            return DrawSunAndMoons(fb, horizonY);

        return DrawMoons(fb, horizonY);
    }

    private void LoadCatalogSkyAssets()
    {
        var renderer = content.Catalog.Tables.Domains.Media.Renderer;
        var celestials = renderer.SkyAssets.Celestials;
        var normalLgt = renderer.Lighting.NormalLightTableName;

        if (!string.IsNullOrEmpty(celestials.Sun))
        {
            state.Celestials.SunImage = assets.TryGetImage(celestials.Sun);

            if (content.Archive.TryReadAllBytes(celestials.Sun, out var sunRaw))
                session.State.Carryover.Render.CaptureSkyPageCelestialBytes(0, sunRaw);
        }

        if (!string.IsNullOrEmpty(normalLgt))
            state.Palette.NormalLightTable = assets.TryGetLightTable(normalLgt);

        LoadMoonDfa(celestials.Moon1, out state.Celestials.Moon1Dfa, ref state.Moons.Moon1);
        LoadMoonDfa(celestials.Moon2, out state.Celestials.Moon2Dfa, ref state.Moons.Moon2);
        LoadIndexedSprites(celestials.Bolt, celestials.Star);
    }

    private void LoadMoonDfa(string assetName, out DfaGraphic? dfa, ref LevelSkyMoonBody body)
    {
        dfa = null;

        if (string.IsNullOrEmpty(assetName) || !content.Archive.TryReadAllBytes(assetName, out var raw))
            return;

        dfa = DfaGraphic.Parse(raw);
        body.Width = (ushort)dfa.Size.X;
        body.Height = (ushort)dfa.Size.Y;
    }

    private void LoadIndexedSprites(string boltTemplate, string starTemplate)
    {
        if (!string.IsNullOrEmpty(boltTemplate))
        {
            for (var i = 0; i < LevelSkyConstants.LightningVariantCount; i++)
            {
                var boltName = LevelSkyMath.SubstituteSingleDigit(boltTemplate, 6, (char)('1' + i));
                state.Celestials.BoltSprites[i] = content.Archive.TryReadAllBytes(boltName, out var rawBolt)
                    ? CfaGraphic.Parse(rawBolt, compressed: false)
                    : null;
            }
        }

        if (!string.IsNullOrEmpty(starTemplate))
        {
            for (var i = 0; i < state.Celestials.StarImages.Length; i++)
            {
                var starName = LevelSkyMath.SubstituteSingleDigit(starTemplate, 4, (char)('1' + i));
                state.Celestials.StarImages[i] = assets.TryGetImage(starName);
            }
        }
    }

    private bool DrawSunAndMoons(ClassicFramebuffer fb, int horizonY)
    {
        if (!projection.TryProjectSkyPoint(0, LevelSkyConstants.SunSphereRadius, 0, out var sunProj))
            return false;

        var sun = state.Celestials.SunImage;

        if (sunProj.Visible && sun != null)
        {
            var sx = (short)(ushort)(sunProj.PosX + state.Clip.ViewCenterX);
            var sy = (short)(ushort)(sunProj.PosY + (ushort)horizonY);
            DrawSkyBody(fb, sx, sy, sun.Size.X, sun.Size.Y, sun.Pixels, horizonY);
        }

        return DrawMoons(fb, horizonY);
    }

    private bool DrawMoons(ClassicFramebuffer fb, int horizonY)
    {
        if (!ComputeMoonPositions(horizonY))
            return false;

        UpdateMoonPhasesAndDraw(fb, horizonY);
        return true;
    }

    private bool ComputeMoonPositions(int horizonY)
    {
        var savedLatOffset = state.Geo.MoonLatitudeOffset;
        var dayAngle = (ushort)((session.Clock.SkyDay & LevelSkyConstants.MoonPhaseMask) << 4);
        var horizonU16 = (ushort)horizonY;

        if (!ProjectMoonOrbit(
                LevelSkyConstants.Moon1SphereY,
                LevelSkyConstants.Moon1SphereZ,
                LevelSkyConstants.Moon1Latitude,
                dayAngle,
                horizonU16,
                ref state.Moons.Moon1))
        {
            state.Geo.MoonLatitudeOffset = savedLatOffset;
            return false;
        }

        if (!ProjectMoonOrbit(
                LevelSkyConstants.Moon2SphereY,
                LevelSkyConstants.Moon2SphereZ,
                LevelSkyConstants.Moon2Latitude,
                dayAngle,
                horizonU16,
                ref state.Moons.Moon2))
        {
            state.Geo.MoonLatitudeOffset = savedLatOffset;
            return false;
        }

        state.Geo.MoonLatitudeOffset = savedLatOffset;
        return true;
    }

    private bool ProjectMoonOrbit(
        ushort sphereY,
        ushort sphereZ,
        ushort latitude,
        ushort dayAngle,
        ushort horizonU16,
        ref LevelSkyMoonBody body)
    {
        var orbit = projection.RotateYz(sphereY, sphereZ, dayAngle);
        state.Geo.MoonLatitudeOffset = latitude;

        if (!projection.TryProjectSkyPoint(orbit.LeftoverLowWord, orbit.RotatedY, orbit.RotatedZ, out var proj))
            return false;

        body.ScreenX = 0xFFFF;

        if (proj.Visible)
        {
            body.ScreenX = (ushort)(proj.PosX + state.Clip.ViewCenterX);
            body.ScreenY = (ushort)(proj.PosY + horizonU16);
        }

        return true;
    }

    private void UpdateMoonPhasesAndDraw(ClassicFramebuffer fb, int horizonY)
    {
        var currentDay = (byte)(session.Clock.SkyDay & 0xFF);

        if (currentDay != state.Moons.MoonPhaseDay)
            RefreshMoonPhases(currentDay);

        DrawMoonBody(fb, in state.Moons.Moon1, horizonY);
        DrawMoonBody(fb, in state.Moons.Moon2, horizonY);
    }

    private void RefreshMoonPhases(byte currentDay)
    {
        state.Moons.MoonPhaseDay = currentDay;
        ushort moon1Frame = currentDay;
        var moon2Frame = (ushort)((moon1Frame + LevelSkyConstants.Moon2PhaseDayShift) & LevelSkyConstants.MoonPhaseMask);

        if (content.IsLoaded)
        {
            var celestials = content.Catalog.Tables.Domains.Media.Renderer.SkyAssets.Celestials;

            if (!string.IsNullOrEmpty(celestials.Moon1))
            {
                LoadAndUnpackMoonPhase(celestials.Moon1, state.Celestials.Moon1Dfa, moon1Frame, ref state.Moons.Moon1);

                if (state.Moons.Moon1.FramePixels.Length > 0)
                {
                    session.State.Carryover.Render.CaptureSkyPageCelestialBytes(
                        WorldRenderCarryover.Moon1SkyPageOffset, state.Moons.Moon1.FramePixels);
                }
            }

            if (!state.Celestials.SimulateDosMoon2PhaseBug && !string.IsNullOrEmpty(celestials.Moon2))
                LoadAndUnpackMoonPhase(celestials.Moon2, state.Celestials.Moon2Dfa, moon2Frame, ref state.Moons.Moon2);

            if (session.Geography.Location.AreaKind != ArenaAreaKind.City
                && !string.IsNullOrEmpty(celestials.Moon2)
                && content.Archive.TryReadAllBytes(celestials.Moon2, out var moon2Raw))
            {
                session.State.Carryover.Render.CaptureScratchTierWindow(
                    moon2Raw, WorldRenderCarryover.ScratchTierBaseOffset);
            }
        }

        if (state.Celestials.SimulateDosMoon2PhaseBug)
            ApplyMoon2DosPhaseResidue();
    }

    private void ApplyMoon2DosPhaseResidue()
    {
        var residue = session.State.Carryover.Render.Moon2SkyResidue;

        if (residue.Length == 0)
        {
            state.Moons.Moon2.FramePixels.AsSpan().Clear();
            return;
        }

        var area = Math.Max(state.Moons.Moon2.Width * state.Moons.Moon2.Height, WorldRenderCarryover.Moon2SkyResidueBytes);

        if (state.Moons.Moon2.FramePixels.Length < area)
            state.Moons.Moon2.FramePixels = new byte[area];

        state.Moons.Moon2.FramePixels.AsSpan().Clear();
        var copyLen = Math.Min(residue.Length, state.Moons.Moon2.FramePixels.Length);
        residue[..copyLen].CopyTo(state.Moons.Moon2.FramePixels);
    }

    private void LoadAndUnpackMoonPhase(string assetName, DfaGraphic? cached, ushort frameIndex, ref LevelSkyMoonBody body)
    {
        if (cached != null && cached.Frames.Count > 0)
        {
            var pixelCount = cached.Size.X * cached.Size.Y;

            if (body.FramePixels.Length != pixelCount)
                body.FramePixels = new byte[pixelCount];

            var srcFrame = frameIndex < cached.Frames.Count ? cached.Frames[frameIndex] : cached.Frames[0];
            srcFrame.AsSpan(0, Math.Min(srcFrame.Length, pixelCount)).CopyTo(body.FramePixels);
            body.Width = (ushort)cached.Size.X;
            body.Height = (ushort)cached.Size.Y;
            return;
        }

        if (!content.IsLoaded
            || !content.Archive.TryReadAllBytes(assetName, out var raw)
            || raw.Length < LevelSkyConstants.DfaHeaderBytes + 2)
            return;

        var width = BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(6, 2));
        var height = BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(8, 2));
        var area = width * height;

        if (area <= 0)
            return;

        if (body.FramePixels.Length != area)
            body.FramePixels = new byte[area];

        body.FramePixels.AsSpan().Clear();
        LevelSkyDfaUnpacker.UnpackDfaFrame(raw, frameIndex, body.FramePixels);
        body.Width = width;
        body.Height = height;
    }

    private void DrawMoonBody(ClassicFramebuffer fb, in LevelSkyMoonBody body, int horizonY)
    {
        if ((short)body.ScreenX >= 0 && body.FramePixels.Length > 0)
            DrawSkyBody(fb, (short)body.ScreenX, (short)body.ScreenY, body.Width, body.Height, body.FramePixels, horizonY);
    }

    private void DrawSkyBody(ClassicFramebuffer fb, int posX, int posY, int width, int height, ReadOnlySpan<byte> pixels, int horizonY)
    {
        if (posX >= state.Clip.ClipRight
            || posX + width <= state.Clip.ClipLeft
            || posY + height <= state.Clip.ClipTop
            || posY >= horizonY)
            return;

        LevelSkyMath.BlitClippedTransparent(
            fb, posX, posY, width, height, pixels, state.Clip.ClipLeft, state.Clip.ClipTop, state.Clip.ClipRight, horizonY, null, -1);
    }
}
