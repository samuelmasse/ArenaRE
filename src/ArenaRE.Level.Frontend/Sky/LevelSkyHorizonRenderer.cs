namespace ArenaRE;

/// <summary>Places and renders distant horizon mountains, scrolling sky clouds, and Morrowind's Red Mountain volcano.</summary>
[Level]
public class LevelSkyHorizonRenderer(
    AppArenaContent content,
    AppAssetCache assets,
    WorldSession session,
    LevelSkyState state,
    LevelSkyProjection projection,
    LevelSkyPaletteController palette)
{
    /// <summary>Synchronizes province-local coordinates and folded latitude angle from active city data.</summary>
    public void SyncLocationGeoMetrics()
    {
        var geo = session.Geography;
        var cityData = session.ActiveCityData;
        var locX = 160;
        var locY = 100;
        var provinceIdx = Math.Clamp(geo.Location.ProvinceIndex, 0, CityDataTable.ProvinceCount - 1);

        if (cityData != null && (uint)provinceIdx < (uint)cityData.Provinces.Count)
        {
            var province = cityData.Provinces[provinceIdx];
            var localIndex = provinceIdx == 8 ? 0 : (geo.Location.LocationId & 0x1F);

            if ((uint)localIndex < (uint)province.Locations.Count)
            {
                var rec = province.Locations[localIndex];
                locX = rec.Position.X;
                locY = rec.Position.Y;
            }

            var bounds = province.MapBounds;
            var provY = (ushort)bounds.Min.Y;
            var provH = (uint)Math.Max(0, bounds.Max.Y - bounds.Min.Y);
            var scaleY = (ushort)((provH * 100u) / 200u);
            var scaledY = (ushort)(((uint)(ushort)locY * scaleY) / 100u);
            var globalY = (ushort)(scaledY + provY);
            var shiftedY = (ushort)(globalY - 0x0064u);
            state.Geo.PlaceLatitude = (ushort)(((ushort)(0u - shiftedY) + 0x0200u) & LevelSkyConstants.AngleMask);
        }
        else
        {
            state.Geo.PlaceLatitude = 0;
        }

        state.Geo.LocationLocalX = (ushort)locX;
        state.Geo.LocationLocalY = (ushort)locY;
    }

    /// <summary>Rebuilds distant volcano, climate horizon mountains, and clear-weather clouds for the current location.</summary>
    public void RebuildSkyObjects()
    {
        palette.EnsureExeTablesLoaded();
        state.Horizon.MountainCount = 0;
        state.Horizon.CloudCount = 0;

        if (!content.IsLoaded)
            return;

        ResolveMountainTemplate(out var mountainTemplate, out var mountainDigitOffset, out var mountainVariants);
        var rng = state.Horizon.PlacementRng;
        rng.Seed = session.Geography.Location.LocationSeed == 0 ? 1u : session.Geography.Location.LocationSeed;
        ushort skyBankFreeBytes = 0xFFFF;
        ReserveVolcanoBankBytes(ref skyBankFreeBytes);
        var mountainAttempts = (rng.Next() & 3) + 2;
        PlaceSkyObjects(rng, false, mountainAttempts, mountainTemplate, mountainDigitOffset, mountainVariants, ref skyBankFreeBytes);

        if (session.Geography.Weather.ActiveWeatherCode == WorldGeography.WeatherClear)
        {
            var cloudTemplate = content.Catalog.Tables.Domains.Media.Renderer.SkyAssets.Cloud;
            rng.Seed += (uint)(ushort)session.Clock.SkyDay;
            PlaceSkyObjects(rng, true, 7, cloudTemplate, 5, 17, ref skyBankFreeBytes);
        }
    }

    /// <summary>Draws Morrowind's distant Red Mountain volcano when visible in the active view.</summary>
    public void DrawVolcano(ClassicFramebuffer fb, int horizonY)
    {
        if (state.Volcano.VolcanoMode == LevelSkyConstants.VolcanoModeNone)
            return;

        if (!projection.TryProjectSkyObject(state.Volcano.VolcanoPosX, state.Volcano.VolcanoPosY, horizonY, out var proj)
            || !proj.Visible)
            return;

        var clipBottom = Math.Min(state.Clip.ClipBottom, horizonY);

        if (state.Volcano.VolcanoMode == LevelSkyConstants.VolcanoModeFarImg)
        {
            var farImg = state.Volcano.VolcanoFarImg;

            if (farImg == null)
                return;

            var drawX = (short)proj.ScreenX - (farImg.Size.X >> 1);
            var drawY = proj.HorizonY - farImg.Size.Y + 2;
            LevelSkyMath.BlitClippedTransparent(
                fb, drawX, drawY, farImg.Size.X, farImg.Size.Y, farImg.Pixels,
                state.Clip.ClipLeft, state.Clip.ClipTop, state.Clip.ClipRight, clipBottom, null, -1);
            return;
        }

        DrawNearVolcanoDfa(fb, proj, clipBottom);
    }

    /// <summary>Projects and blits either the sky cloud table or horizon mountain table with active twilight shading.</summary>
    public void DrawSkyObjects(ClassicFramebuffer fb, bool isCloud, int horizonY)
    {
        var count = isCloud ? state.Horizon.CloudCount : state.Horizon.MountainCount;

        if (count <= 0)
            return;

        var table = isCloud ? state.Horizon.SkyClouds : state.Horizon.SkyMountains;
        var clipBottom = Math.Max(state.Clip.ClipTop, horizonY - 1);
        var shadeRow = palette.ActiveSkyShadeRow;

        for (var i = 0; i < count; i++)
        {
            ref readonly var entry = ref table[i];

            if (entry.Image == null)
                continue;

            if (!projection.TryProjectSkyObject(entry.PosX, entry.PosY, horizonY, out var proj) || !proj.Visible)
                continue;

            var imgW = entry.Image.Size.X;
            var imgH = entry.Image.Size.Y;
            var screenX = (short)proj.ScreenX - (imgW >> 1);
            var screenY = isCloud ? (int)entry.CloudY : (proj.HorizonY - imgH + 1);
            LevelSkyMath.BlitClippedTransparent(
                fb,
                screenX,
                screenY,
                imgW,
                imgH,
                entry.Image.Pixels,
                state.Clip.ClipLeft,
                state.Clip.ClipTop,
                state.Clip.ClipRight,
                clipBottom,
                state.Palette.NormalLightTable,
                shadeRow);
        }
    }

    private void ResolveMountainTemplate(out string templateName, out int digitOffset, out int variantCount)
    {
        var skyAssets = content.Catalog.Tables.Domains.Media.Renderer.SkyAssets;
        var climate = session.Geography.Weather.ClimateCode;

        if (climate is 4 or 1)
        {
            digitOffset = 6;
            variantCount = 11;
            templateName = skyAssets.MountainSnow;
        }
        else if (climate is 3 or 5)
        {
            digitOffset = 6;
            variantCount = 4;
            templateName = skyAssets.MountainDesert;
        }
        else
        {
            digitOffset = 4;
            variantCount = 10;
            templateName = skyAssets.MountainTemp;
        }
    }

    private void ReserveVolcanoBankBytes(ref ushort skyBankFreeBytes)
    {
        if (!SetupVolcano())
            return;

        var celestials = content.Catalog.Tables.Domains.Media.Renderer.SkyAssets.Celestials;
        var volcanoAsset = state.Volcano.VolcanoMode == LevelSkyConstants.VolcanoModeNearDfa
            ? celestials.VolcanoNearDfa
            : celestials.VolcanoFarImg;

        if (!string.IsNullOrEmpty(volcanoAsset)
            && content.Archive.TryGetEntrySize(volcanoAsset, out var volcanoBytes)
            && volcanoBytes <= skyBankFreeBytes)
        {
            skyBankFreeBytes = (ushort)(skyBankFreeBytes - (ushort)volcanoBytes);
        }
    }

    private bool SetupVolcano()
    {
        state.Volcano.VolcanoMode = LevelSkyConstants.VolcanoModeNone;

        if (session.Geography.Location.ProvinceIndex != LevelSkyConstants.VolcanoProvince || !palette.IsOutdoorArea)
            return false;

        var locX = state.Geo.LocationLocalX;
        var locY = state.Geo.LocationLocalY;
        var deltaX = (ushort)(LevelSkyConstants.VolcanoWorldX - locX);

        if ((short)deltaX < 0)
            deltaX = (ushort)(0u - deltaX);

        var deltaY = (ushort)(LevelSkyConstants.VolcanoWorldY - locY);

        if ((short)deltaY < 0)
            deltaY = (ushort)(0u - deltaY);

        if (deltaX > deltaY)
            (deltaX, deltaY) = (deltaY, deltaX);

        var approxDist = (ushort)((deltaX >> 2) + deltaY);
        var nameIndex = approxDist < LevelSkyConstants.VolcanoFarDistance ? 1 : 2;
        state.Volcano.VolcanoMode = (byte)(nameIndex + 1);
        LoadVolcanoAsset();
        var heading = LevelSkyMath.ComputeHeading(LevelSkyConstants.VolcanoWorldX, locY, locX, LevelSkyConstants.VolcanoWorldY);
        var circlePos = projection.PointOnSkyCircle(heading);
        state.Volcano.VolcanoPosX = circlePos.First;
        state.Volcano.VolcanoPosY = circlePos.Second;
        return true;
    }

    private void LoadVolcanoAsset()
    {
        var celestials = content.Catalog.Tables.Domains.Media.Renderer.SkyAssets.Celestials;

        if (state.Volcano.VolcanoMode == LevelSkyConstants.VolcanoModeNearDfa)
        {
            if (state.Volcano.VolcanoNearDfa == null
                && !string.IsNullOrEmpty(celestials.VolcanoNearDfa)
                && content.Archive.TryReadAllBytes(celestials.VolcanoNearDfa, out var rawDfa))
                state.Volcano.VolcanoNearDfa = DfaGraphic.Parse(rawDfa);
        }
        else if (state.Volcano.VolcanoFarImg == null && !string.IsNullOrEmpty(celestials.VolcanoFarImg))
        {
            state.Volcano.VolcanoFarImg = assets.TryGetImage(celestials.VolcanoFarImg);
        }
    }

    private void PlaceSkyObjects(
        ArenaRng rng,
        bool isCloud,
        int attemptCount,
        string templateName,
        int digitOffset,
        int variantCount,
        ref ushort skyBankFreeBytes)
    {
        if (variantCount <= 0 || string.IsNullOrEmpty(templateName))
            return;

        var targetArray = isCloud ? state.Horizon.SkyClouds : state.Horizon.SkyMountains;
        var count = isCloud ? state.Horizon.CloudCount : state.Horizon.MountainCount;

        for (var attempt = 0; attempt < attemptCount && count < targetArray.Length; attempt++)
        {
            var variant = rng.Next() % variantCount;

            if (variant == 0)
                variant = variantCount;

            if (variant / 10 > 255)
                break;

            var assetName = LevelSkyMath.FormatNumberedAssetName(templateName, digitOffset, variantCount, variant);

            if (!TryReserveSkyObjectImage(assetName, ref skyBankFreeBytes, out var img))
                continue;

            ushort cloudY = isCloud ? (ushort)(rng.Next() & 0x003Fu) : (ushort)0;
            var circlePos = projection.PointOnSkyCircle((ushort)(rng.Next() & LevelSkyConstants.AngleMask));
            targetArray[count++] = new()
            {
                Image = img,
                PosX = circlePos.First,
                PosY = circlePos.Second,
                CloudY = cloudY,
            };
        }

        if (isCloud)
            state.Horizon.CloudCount = count;
        else state.Horizon.MountainCount = count;
    }

    private bool TryReserveSkyObjectImage(string assetName, ref ushort skyBankFreeBytes, out ImgGraphic? img)
    {
        img = null;
        var rawSize = 0;

        if (content.Archive.TryGetEntrySize(assetName, out rawSize))
        {
            if (rawSize > 0xFFFF || (ushort)rawSize > skyBankFreeBytes)
                return false;
        }

        img = assets.TryGetImage(assetName);

        if (img == null)
            return false;

        if (rawSize > 0)
            skyBankFreeBytes = (ushort)(skyBankFreeBytes - (ushort)rawSize);

        return true;
    }

    private void DrawNearVolcanoDfa(ClassicFramebuffer fb, SkyObjectProjection proj, int clipBottom)
    {
        var dfa = state.Volcano.VolcanoNearDfa;

        if (dfa == null || dfa.Frames.Count == 0)
            return;

        var dfaW = dfa.Size.X;
        var dfaH = dfa.Size.Y;
        var dfaDrawX = (short)proj.ScreenX - (dfaW >> 1);

        if (dfaDrawX >= state.Clip.ClipRight || dfaDrawX + dfaW <= state.Clip.ClipLeft)
            return;

        var frameIndex = (int)(state.Volcano.VolcanoFrameCounter % (uint)dfa.Frames.Count);
        LevelSkyMath.BlitClippedTransparent(
            fb,
            dfaDrawX,
            proj.HorizonY - dfaH + 1,
            dfaW,
            dfaH,
            dfa.Frames[frameIndex],
            state.Clip.ClipLeft,
            state.Clip.ClipTop,
            state.Clip.ClipRight,
            clipBottom,
            null,
            -1);
    }
}
