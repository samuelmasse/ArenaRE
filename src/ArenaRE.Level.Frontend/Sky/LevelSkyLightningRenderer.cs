namespace ArenaRE;

/// <summary>Steps and renders thunderstorm sky flash overlays and distant horizon lightning bolts.</summary>
[Level]
public class LevelSkyLightningRenderer(
    AppArenaContent content,
    WorldSession session,
    LevelSkyState state,
    LevelSkyEffectState effects,
    LevelSkyProjection projection,
    LevelSkyCelestialRenderer celestials)
{
    /// <summary>Advances active thunderstorm lightning frames or rolls a new spontaneous nighttime strike.</summary>
    public void StepLightningTick()
    {
        if (effects.Lightning.BoltFrameIndex >= 0)
        {
            AdvanceActiveBolt();
            return;
        }

        if ((session.Geography.Weather.ActiveWeatherCode & 0x7F) != 1)
            return;

        var skyTime = (ushort)Math.Clamp(session.Clock.SkyTime, 0, 1023);

        if (skyTime >= LevelSkyConstants.SunriseSkyTime && skyTime <= LevelSkyConstants.SunsetSkyTime)
            return;

        if (!session.Geography.Weather.HasThunder)
            return;

        var spawnRoll = session.Rng.Next();

        if (spawnRoll > LevelSkyConstants.BoltSpawnRollMax)
            return;

        var variant = (spawnRoll & 0xFF) % LevelSkyConstants.LightningVariantCount;
        var circlePos = projection.PointOnSkyCircle((ushort)(session.Rng.Next() & LevelSkyConstants.AngleMask));
        effects.Lightning.BoltVariant = variant;
        effects.Lightning.BoltWorldX = circlePos.First;
        effects.Lightning.BoltWorldY = circlePos.Second;
        effects.Lightning.BoltFrameIndex = 0;
        effects.Lightning.LightningJustTriggered = true;
    }

    /// <summary>Draws the active thunderstorm sky flash and horizon bolt sprite if a strike is in progress.</summary>
    public void DrawLightningOverlay(ClassicFramebuffer fb, int horizonY)
    {
        effects.Lightning.RenderedBoltFrameIndex = -1;

        if (!content.IsLoaded)
            return;

        if ((session.Geography.Weather.ActiveWeatherCode & 0x7F) != 1 || !session.Geography.Weather.HasThunder)
            return;

        var skyTime = (ushort)Math.Clamp(session.Clock.SkyTime, 0, 1023);

        if (skyTime >= LevelSkyConstants.SunriseSkyTime && skyTime <= LevelSkyConstants.SunsetSkyTime)
            return;

        var frame = effects.Lightning.BoltFrameIndex;

        if ((uint)frame >= LevelSkyConstants.LightningFrameCount)
        {
            TrySpawnSpontaneousBolt();
            return;
        }

        effects.Lightning.RenderedBoltFrameIndex = frame;
        celestials.EnsureSkyGraphicsLoaded();
        var flashColors = content.Catalog.Tables.Domains.Media.Renderer.SkyMotion.LightningFlashColors;
        LevelSkyMath.FillSkyRect(fb, 0, 0, LevelSkyConstants.ScreenWidth, horizonY, flashColors[frame]);

        if (projection.TryProjectSkyObject(effects.Lightning.BoltWorldX, effects.Lightning.BoltWorldY, horizonY, out var proj)
            && proj.Visible)
        {
            var bolts = state.Celestials.BoltSprites;
            var bolt = (uint)effects.Lightning.BoltVariant < LevelSkyConstants.LightningVariantCount
                ? bolts[effects.Lightning.BoltVariant]
                : null;

            if (bolt != null && frame < bolt.Frames.Count)
            {
                var imgW = bolt.Size.X;
                var imgH = bolt.Size.Y;
                var dstX = (short)proj.ScreenX - (imgW >> 1);
                var dstY = proj.HorizonY - imgH + 1;
                LevelSkyMath.BlitClippedTransparent(
                    fb,
                    dstX,
                    dstY,
                    imgW,
                    imgH,
                    bolt.Frames[frame],
                    state.Clip.ClipLeft,
                    state.Clip.ClipTop,
                    state.Clip.ClipRight,
                    horizonY,
                    null,
                    -1);
            }
        }

        AdvanceActiveBolt();
    }

    private void TrySpawnSpontaneousBolt()
    {
        var spawnRoll = session.Rng.Next();

        if (spawnRoll > LevelSkyConstants.BoltSpawnRollMax)
            return;

        var variant = (spawnRoll & 0xFF) % LevelSkyConstants.LightningVariantCount;
        var circlePos = projection.PointOnSkyCircle((ushort)(session.Rng.Next() & LevelSkyConstants.AngleMask));
        effects.Lightning.BoltVariant = variant;
        effects.Lightning.BoltWorldX = circlePos.First;
        effects.Lightning.BoltWorldY = circlePos.Second;
        effects.Lightning.BoltFrameIndex = 0;
        effects.Lightning.LightningJustTriggered = false;
    }

    private void AdvanceActiveBolt()
    {
        if (effects.Lightning.LightningJustTriggered)
        {
            effects.Lightning.LightningJustTriggered = false;
            return;
        }

        var nextFrame = effects.Lightning.BoltFrameIndex + 1;

        if (nextFrame >= LevelSkyConstants.LightningFrameCount)
        {
            effects.Lightning.BoltFrameIndex = -1;
            effects.Lightning.PendingThunderSound = true;
        }
        else
        {
            effects.Lightning.BoltFrameIndex = nextFrame;
        }
    }
}
