namespace ArenaRE;

/// <summary>Camera projection, viewport sizing, and world push-constant packing for the Modern Vulkan 3D renderer.</summary>
public static class LevelVulkanSceneMath
{
    /// <summary>Classic 320x147 vertical perspective focal length corresponding to <c>ProjScaleY = 160</c>.</summary>
    public const float BaseFocalY = LevelRenderConstants.ProjScaleY / (LevelClassicHudRenderer.HudTopY * 0.5f);

    private const float NearPlane = 2f;
    private const float FarPlane = 131072f;
    private const float HudHeightFraction = LevelClassicHudRenderer.HudTopY / (float)ClassicFramebuffer.Height;

    /// <summary>Computes the active viewport rectangle and focal lengths for classic-HUD or full-height views.</summary>
    public static (Box2 VpRect, float FocalX, float FocalY) ComputeViewport(VkExtent2D extent, bool fullHeight)
    {
        var w = (float)Math.Max(1u, extent.Width);
        var h = (float)Math.Max(1u, extent.Height);
        var aspect = w / h;
        var targetAspect = AppVulkanPresenter.ClassicDisplayAspect;

        if (fullHeight)
        {
            if (aspect >= targetAspect)
                return (new(Vec2.Zero, (w, h)), targetAspect / aspect, BaseFocalY * HudHeightFraction);

            var vertFocalY = BaseFocalY * HudHeightFraction * (aspect / targetAspect);
            return (new(Vec2.Zero, (w, h)), 1f, vertFocalY);
        }

        if (aspect >= targetAspect)
        {
            var vpH = h * HudHeightFraction;
            var focalX = targetAspect / aspect;
            return (new(Vec2.Zero, (w, vpH)), focalX, BaseFocalY);
        }

        var contentH = w / targetAspect;
        var topY = (h - contentH) * 0.5f;
        var vpHeight = contentH * HudHeightFraction;
        return (new((0f, topY), (w, topY + vpHeight)), 1f, BaseFocalY);
    }

    /// <summary>Builds a distortion-free, zero-roll perspective view-projection matrix from yaw and true 3D pitch.</summary>
    public static Mat4 BuildViewProjection(in InterpolatedCameraPose cam, float focalX, float focalY)
    {
        var s = MathF.Sin(cam.HeadingRad);
        var c = MathF.Cos(cam.HeadingRad);
        var sp = MathF.Sin(cam.PitchRad);
        var cp = MathF.Cos(cam.PitchRad);
        var a = FarPlane / (FarPlane - NearPlane);
        var b = -(FarPlane * NearPlane) / (FarPlane - NearPlane);

        // True orthonormal 3D camera basis rotated around horizontal Right = (c, 0, -s) (zero roll, zero distortion).
        var ux = -sp * s;
        var uy = cp;
        var uz = -sp * c;
        var fx = cp * s;
        var fy = sp;
        var fz = cp * c;

        var dotR = cam.CamX * c - cam.CamZ * s;
        var dotU = cam.CamX * ux + cam.EyeUp * uy + cam.CamZ * uz;
        var dotF = cam.CamX * fx + cam.EyeUp * fy + cam.CamZ * fz;

        var row0 = new Vec4(focalX * c, 0f, -focalX * s, -focalX * dotR);
        var row1 = new Vec4(focalY * ux, focalY * uy, focalY * uz, -focalY * dotU);
        var row2 = new Vec4(a * fx, a * fy, a * fz, -a * dotF + b);
        var row3 = new Vec4(fx, fy, fz, -dotF);
        return Mat4.CreateRows(row0, row1, row2, row3);
    }

    /// <summary>Packs camera pose, dynamic lighting, distance fog, and screen-tint parameters into world push constants.</summary>
    public static ArenaWorldPushConstants BuildWorldPushConstants(
        LevelClassicLightEngine lightEngine,
        LevelVulkanAssets assets,
        in InterpolatedCameraPose camera,
        Mat4 viewProj,
        uint lightCount,
        float maxDrawDist,
        Vec4 hurtTint,
        float interpAlpha)
    {
        var isOutdoor = lightEngine.IsOutdoor;
        var isFog = lightEngine.IsFogActive;
        var isFogOverlay = lightEngine.IsFogOverlayActive;
        var isFullDay = lightEngine.IsFullDaylight;
        var lightRowLimit = isFullDay ? 0f : lightEngine.LightRowLimit;
        var darkRow = isFullDay ? 0f : lightEngine.LightRowDark;
        var diagDrawDist = maxDrawDist * 1.42f;
        var fogStart = isFog ? 480f : (isFullDay ? 1e9f : diagDrawDist * 0.85f);
        var fogEnd = isFog ? 896f : (isFullDay ? 0f : diagDrawDist);
        var fogNoiseTexId = isFogOverlay ? assets.GetOrUploadFogNoiseTexture(lightEngine.GetFogNoiseMap()) : 0u;
        var packedCountAndNoise = (lightCount & 0xFFu) | ((fogNoiseTexId & 0x1FFFu) << 8);
        var scrollX = ((uint)MathF.Floor((lightEngine.FogScrollX + 4f * interpAlpha) * 0.5f)) & 0xFFFu;
        var scrollY = ((uint)MathF.Floor((lightEngine.FogScrollY + 4f * interpAlpha) * 0.5f)) & 0xFFFu;
        var packedFogFillAndScroll = (lightEngine.FogFillColor & 0xFFu) | (scrollX << 8) | (scrollY << 20);
        var outdoorFlags = (isOutdoor ? 1u : 0u) | (isFog ? 2u : 0u) | (isFogOverlay ? 4u : 0u);
        return new()
        {
            ViewProj = viewProj,
            CamPosAndMaxDist = (camera.CamX, camera.EyeUp, camera.CamZ, fogEnd),
            LightParams = (lightRowLimit, lightEngine.BehindWallPenalty, darkRow, fogStart),
            RenderFlags = (packedCountAndNoise, packedFogFillAndScroll, isFullDay ? 1u : 0u, outdoorFlags),
            HurtTint = hurtTint,
        };
    }
}
