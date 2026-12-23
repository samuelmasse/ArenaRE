namespace ArenaRE;

/// <summary>Manages F3 hurt-display modes, 16-step combat roll shake, cross-hatch hurt flash, and slanted viewport shake.</summary>
[Level]
public class LevelSkyHurtRenderer(
    AppArenaContent content,
    WorldSession session,
    LevelPlayerMotor motor,
    LevelSkyState state,
    LevelSkyEffectState effects)
{
    private readonly byte[] shakeScratch = new byte[ClassicFramebuffer.PixelCount];

    /// <summary>Gets whether a combat hurt-shake sequence is actively overriding view shake.</summary>
    public bool IsHurtShakeActive =>
        session.State.Carryover.Render.HurtTableKind != 0 && session.State.Carryover.Render.HurtFlashStep != 0;

    /// <summary>Returns the catalog F3 hurt-display mode label for <paramref name="mode"/>.</summary>
    public string GetHurtDisplayModeName(int mode)
    {
        var names = content.IsLoaded ? content.Catalog.Tables.Domains.Media.Renderer.SkyAssets.Celestials.FlashModeNames : [];
        return mode switch
        {
            LevelSkyConstants.HurtModeNormalRoll => names.Length > 0 ? names[0] : "",
            LevelSkyConstants.HurtModeSevereRoll => names.Length > 1 ? names[1] : "",
            LevelSkyConstants.HurtModeCrossHatch => names.Length > 2 ? names[2] : "",
            _ => "Off",
        };
    }

    /// <summary>Cycles the hurt-display mode through Normal roll, Severe roll, and Cross hatch, returning the HUD label.</summary>
    public string CycleHurtDisplayMode()
    {
        var next = effects.Hurt.HurtDisplayMode + 1;

        if (next >= 3)
            next = 0;

        effects.Hurt.HurtDisplayMode = next;
        return GetHurtDisplayModeName(next);
    }

    /// <summary>Arms the 16-step hurt roll shake or single-frame cross-hatch flash when no sequence is already active.</summary>
    public void TriggerHurtFlash(bool isHeavy)
    {
        var renderCarry = session.State.Carryover.Render;

        if (renderCarry.HurtTableKind != 0)
            return;

        renderCarry.HurtTableKind = isHeavy ? (byte)2 : (byte)1;
        renderCarry.HurtFlashStep = 0;

        if (effects.Hurt.HurtDisplayMode == LevelSkyConstants.HurtModeCrossHatch)
            effects.Hurt.PendingCrossHatch = true;
    }

    /// <summary>Synchronizes newly triggered hurt flashes from player motor feedback state.</summary>
    public void SyncMotorHurtFlash()
    {
        var curTicks = motor.Feedback.HurtFlashTicks;
        var curSerial = motor.Feedback.HurtEventSerial;

        if ((curSerial != effects.Hurt.LastMotorHurtSerial && curTicks > 0)
            || curTicks > effects.Hurt.LastMotorHurtTicks)
            TriggerHurtFlash(curTicks >= 6);

        effects.Hurt.LastMotorHurtTicks = curTicks;
        effects.Hurt.LastMotorHurtSerial = curSerial;
    }

    /// <summary>Advances the 16-step hurt shake or cross-hatch state by one PIT tick.</summary>
    public void StepHurtFlashTick()
    {
        var renderCarry = session.State.Carryover.Render;

        if (!motor.IsInWater)
            renderCarry.HurtViewBobOffset = 0;

        if (renderCarry.HurtTableKind == 0)
            return;

        if (effects.Hurt.HurtDisplayMode == LevelSkyConstants.HurtModeCrossHatch)
        {
            renderCarry.HurtTableKind = 0;
            renderCarry.HurtFlashStep = 0;
            effects.Hurt.PendingCrossHatch = true;
            renderCarry.HurtViewBobOffset = 0;
            return;
        }

        var nextStep = (renderCarry.HurtFlashStep + 1) & 0x0F;
        renderCarry.HurtFlashStep = nextStep;

        if (nextStep == 0)
        {
            renderCarry.HurtTableKind = 0;
            return;
        }

        renderCarry.HurtViewBobOffset = ResolveShakeStepOffset(nextStep);
    }

    /// <summary>Applies pending cross-hatch hurt flash and optional in-place slanted viewport shake.</summary>
    public void ApplyHurtAndShake(ClassicFramebuffer fb, bool applyShake)
    {
        if (effects.Lightning.SuppressDynamicStep)
            return;

        SyncMotorHurtFlash();

        if (!effects.Hurt.HurtSteppedThisWeatherTick)
            StepHurtFlashTick();

        effects.Hurt.HurtSteppedThisWeatherTick = false;

        if (effects.Hurt.PendingCrossHatch)
        {
            DrawCrossHatchOverlay(fb);
            effects.Hurt.PendingCrossHatch = false;
        }

        if (!applyShake)
            return;

        var shake = IsHurtShakeActive
            ? session.State.Carryover.Render.HurtViewBobOffset
            : (motor.IsInWater && !motor.IsLevitating ? (short)motor.Bob.WaterBobOffset : (short)0);

        if (shake != 0)
            PresentViewWithShake(fb, shake);
    }

    /// <summary>Applies power-of-2 slanted diagonal strip distortion across the active clip rectangle.</summary>
    public bool PresentViewWithShake(ClassicFramebuffer fb, short shakeOffset)
    {
        if (shakeOffset == 0)
            return true;

        var negative = shakeOffset < 0;
        var absShake = negative ? (ushort)(0u - (ushort)shakeOffset) : (ushort)shakeOffset;
        var shift = (byte)(absShake & 0x1Fu);
        var powVal = shift < 16 ? (ushort)(1u << shift) : (ushort)0;
        var halfVal = (ushort)(powVal >> 1);
        var halfOffset = negative ? (ushort)(0u - halfVal) : halfVal;
        var colDelta = negative ? (ushort)0xFFFF : (ushort)1;
        var rowDelta = negative ? (ushort)LevelSkyConstants.ScreenWidth : LevelSkyConstants.NegScreenWidth;
        var rawRows = (ushort)((ushort)(state.Clip.ClipBottom - state.Clip.ClipTop) + 1u);
        var bandRows = shift < 16 ? (ushort)(rawRows >> shift) : (ushort)0;
        var rawCols = (ushort)((ushort)(state.Clip.ClipRight - state.Clip.ClipLeft) + 1u);
        var bandDwords = (ushort)((shift < 16 ? (ushort)(rawCols >> shift) : (ushort)0) >> 2);
        var stripCount = (byte)(powVal & 0xFFu);

        if (bandRows == 0 || stripCount == 0)
            return false;

        RunDiagonalShakeBlit(fb, halfOffset, colDelta, rowDelta, bandRows, bandDwords, stripCount);
        return true;
    }

    private short ResolveShakeStepOffset(int nextStep)
    {
        if (!content.IsLoaded)
            return 0;

        var motion = content.Catalog.Tables.Domains.Media.Renderer.SkyMotion;
        var bob = session.State.Carryover.Render.HurtTableKind == 2 ? motion.HurtShakeHeavy[nextStep] : motion.HurtShakeLight[nextStep];

        if (effects.Hurt.HurtDisplayMode == LevelSkyConstants.HurtModeSevereRoll)
        {
            if (bob == 1)
                return 2;

            if (bob == -1)
                return -2;
        }
        else if (effects.Hurt.HurtDisplayMode != LevelSkyConstants.HurtModeNormalRoll)
        {
            return 0;
        }

        return bob;
    }

    private void RunDiagonalShakeBlit(
        ClassicFramebuffer fb,
        ushort halfOffset,
        ushort colDelta,
        ushort rowDelta,
        ushort bandRows,
        ushort bandDwords,
        byte stripCount)
    {
        var dstPixels = fb.Pixels;
        var copyLimit = Math.Min(ClassicFramebuffer.PixelCount, (state.Clip.ClipBottom + 1) * LevelSkyConstants.ScreenWidth);
        dstPixels[..copyLimit].CopyTo(shakeScratch.AsSpan(0, copyLimit));
        var limitOff = (ushort)((state.Clip.ClipBottom + 1) * LevelSkyConstants.ScreenWidth);
        var srcOff = (ushort)(state.Clip.ClipTop * LevelSkyConstants.ScreenWidth + state.Clip.ClipLeft);
        var dstOff = ComputeInitialShakeDstOffset(srcOff, halfOffset);
        var skipBytes = (ushort)(bandDwords << 2);

        for (byte pass = 0; pass < stripCount; pass++)
        {
            for (ushort row = 0; row < bandRows; row++)
            {
                BlitShakeRowStrips(dstPixels, copyLimit, limitOff, rowDelta, bandDwords, skipBytes, stripCount, dstOff, srcOff);
                dstOff = (ushort)(dstOff + LevelSkyConstants.ScreenWidth);
                srcOff = (ushort)(srcOff + LevelSkyConstants.ScreenWidth);
            }

            dstOff = (ushort)(dstOff + colDelta);
        }
    }

    private void BlitShakeRowStrips(
        Span<byte> dstPixels,
        int copyLimit,
        ushort limitOff,
        ushort rowDelta,
        ushort bandDwords,
        ushort skipBytes,
        byte stripCount,
        ushort dstOff,
        ushort srcOff)
    {
        for (byte strip = 0; strip < stripCount; strip++)
        {
            if (dstOff < limitOff)
            {
                for (ushort dw = 0; dw < bandDwords; dw++)
                {
                    if ((uint)(dstOff + 3) < (uint)dstPixels.Length && (uint)(srcOff + 3) < (uint)copyLimit)
                    {
                        dstPixels[dstOff] = shakeScratch[srcOff];
                        dstPixels[dstOff + 1] = shakeScratch[srcOff + 1];
                        dstPixels[dstOff + 2] = shakeScratch[srcOff + 2];
                        dstPixels[dstOff + 3] = shakeScratch[srcOff + 3];
                    }

                    dstOff = (ushort)(dstOff + 4u);
                    srcOff = (ushort)(srcOff + 4u);
                }

                dstOff = (ushort)(dstOff + rowDelta);

                if (dstOff >= limitOff)
                    break;
            }
            else
            {
                dstOff = (ushort)(dstOff + skipBytes);
                srcOff = (ushort)(srcOff + skipBytes);
                dstOff = (ushort)(dstOff + rowDelta);
            }
        }
    }

    private static ushort ComputeInitialShakeDstOffset(ushort srcOff, ushort halfOffset)
    {
        var dstOff = (ushort)(srcOff - halfOffset);
        var doubledHalf = (ushort)(halfOffset + halfOffset);

        if ((short)doubledHalf < 0)
        {
            var negRowIdx = (ushort)((ushort)(0u - doubledHalf) >> 1);
            return (ushort)(dstOff - (ushort)(negRowIdx * LevelSkyConstants.ScreenWidth));
        }

        var rowIdx = (ushort)(doubledHalf >> 1);
        return (ushort)(dstOff + (ushort)(rowIdx * LevelSkyConstants.ScreenWidth));
    }

    private static void DrawCrossHatchOverlay(ClassicFramebuffer fb)
    {
        var pixels = fb.Pixels;
        var rowBase = 0;

        for (var rem = LevelSkyConstants.ViewportFlashRows; rem > 0; rem--)
        {
            var pxOff = rowBase + (rem & 1);

            for (var group = 0; group < LevelSkyConstants.ViewportFlashGroupsPerRow; group++)
            {
                pixels[pxOff] = LevelSkyConstants.CrossHatchHurtColor;
                pixels[pxOff + 2] = LevelSkyConstants.CrossHatchHurtColor;
                pixels[pxOff + 4] = LevelSkyConstants.CrossHatchHurtColor;
                pixels[pxOff + 6] = LevelSkyConstants.CrossHatchHurtColor;
                pxOff += 8;
            }

            rowBase += LevelSkyConstants.ScreenWidth;
        }
    }
}
