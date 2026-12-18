namespace ArenaRE;

/// <summary>Fixed-point celestial sphere rotations and distant sky-circle projections.</summary>
[Level]
public class LevelSkyProjection(
    AppArenaContent content,
    WorldSession session,
    LevelPlayerMotor motor,
    LevelSkyState state)
{
    /// <summary>Rotates <c>(posY, posZ)</c> by 0..511 angle using Q15 trig tables, preserving the low product word.</summary>
    public SkyRotateYzResult RotateYz(ushort posY, ushort posZ, ushort angle)
    {
        var sinVal = ReadTrigSin(angle);
        var cosVal = ReadTrigCos(angle);
        var doubledY = (ushort)(posY + posY);
        var doubledZ = (ushort)(posZ + posZ);
        var newY = (ushort)(LevelSkyMath.SignedMulHi(doubledY, cosVal) + LevelSkyMath.SignedMulHi(doubledZ, sinVal));
        var newZ = (ushort)(
            LevelSkyMath.SignedMulHi(doubledY, LevelSkyMath.NegateTrigSat(sinVal)) + LevelSkyMath.SignedMulHi(doubledZ, cosVal));
        var leftoverLow = LevelSkyMath.SignedMulLo(doubledZ, cosVal);
        return new(leftoverLow, newY, newZ);
    }

    /// <summary>Rotates <c>(posX, posZ)</c> by 0..511 angle using Q15 trig tables.</summary>
    public SkyRotatePair RotateXz(ushort posX, ushort posZ, ushort angle)
    {
        var sinVal = ReadTrigSin(angle);
        var cosVal = ReadTrigCos(angle);
        var doubledX = (ushort)(posX + posX);
        var doubledZ = (ushort)(posZ + posZ);
        var newX = (ushort)(
            LevelSkyMath.SignedMulHi(doubledX, cosVal) + LevelSkyMath.SignedMulHi(doubledZ, LevelSkyMath.NegateTrigSat(sinVal)));
        var newZ = (ushort)(LevelSkyMath.SignedMulHi(doubledX, sinVal) + LevelSkyMath.SignedMulHi(doubledZ, cosVal));
        return new(newX, newZ);
    }

    /// <summary>Rotates <c>(posX, posY)</c> by 0..511 angle using Q15 trig tables.</summary>
    public SkyRotatePair RotateXy(ushort posX, ushort posY, ushort angle)
    {
        var sinVal = ReadTrigSin(angle);
        var cosVal = ReadTrigCos(angle);
        var doubledX = (ushort)(posX + posX);
        var doubledY = (ushort)(posY + posY);
        var newX = (ushort)(LevelSkyMath.SignedMulHi(doubledX, cosVal) + LevelSkyMath.SignedMulHi(doubledY, sinVal));
        var newY = (ushort)(
            LevelSkyMath.SignedMulHi(doubledX, LevelSkyMath.NegateTrigSat(sinVal)) + LevelSkyMath.SignedMulHi(doubledY, cosVal));
        return new(newX, newY);
    }

    /// <summary>Perspective-projects 3D camera coordinates with signed 16-bit division overflow checks.</summary>
    public bool TryProjectPoint(ushort posX, ushort posY, ushort posZ, out SkyScreenPoint screenPoint)
    {
        if (!LevelSkyMath.TrySignedScaleDivide(posX, state.Clip.ProjScaleX, posZ, out var sx)
            || !LevelSkyMath.TrySignedScaleDivide(posY, state.Clip.ProjScaleY, posZ, out var sy))
        {
            screenPoint = default;
            return false;
        }

        screenPoint = new(sx, sy);
        return true;
    }

    /// <summary>Computes a point on the 20,000-unit distant sky circle for compass <paramref name="heading"/>.</summary>
    public SkyRotatePair PointOnSkyCircle(ushort heading)
    {
        var sinVal = ReadTrigSin(heading);
        var cosVal = ReadTrigCos(heading);
        var halfX = LevelSkyMath.SignedMulHi(LevelSkyConstants.SkyCircleScale, sinVal);
        var halfY = LevelSkyMath.SignedMulHi(LevelSkyConstants.SkyCircleScale, cosVal);
        return new((ushort)(halfX + halfX), (ushort)(halfY + halfY));
    }

    /// <summary>Rotates a celestial sphere point by solar time, latitude, and player heading, then projects if visible.</summary>
    public bool TryProjectSkyPoint(ushort posX, ushort posY, ushort posZ, out SkyPointProjection projection)
    {
        var skyTime = (ushort)Math.Clamp(session.Clock.SkyTime, 0, 1023);
        var timeAngle = (ushort)((skyTime >> 1) & LevelSkyConstants.AngleMask);
        var xyRot = RotateXy(posX, posY, timeAngle);
        var latSum = (ushort)(state.Geo.PlaceLatitude + state.Geo.MoonLatitudeOffset);
        var latAngle = (ushort)((ushort)(0u - latSum) & LevelSkyConstants.AngleMask);
        var yzRot = RotateYz(xyRot.Second, posZ, latAngle);
        var headingAngle = (ushort)(motor.Heading & LevelSkyConstants.AngleMask);
        var xzRot = RotateXz(xyRot.First, yzRot.RotatedZ, headingAngle);

        if ((short)xzRot.Second <= LevelSkyConstants.CelestialMinDepth)
        {
            projection = new(xzRot.First, yzRot.RotatedY, false);
            return true;
        }

        if (!TryProjectPoint(xzRot.First, yzRot.RotatedY, xzRot.Second, out var screenPt))
        {
            projection = default;
            return false;
        }

        projection = new(screenPt.ScreenX, screenPt.ScreenY, true);
        return true;
    }

    /// <summary>Rotates a distant horizon circle point by player heading and projects onto screen X.</summary>
    public bool TryProjectSkyObject(ushort posX, ushort posY, int horizonY, out SkyObjectProjection projection)
    {
        var heading = (ushort)(motor.Heading & LevelSkyConstants.AngleMask);
        var rotated = RotateXz(posX, posY, heading);

        if ((short)rotated.Second <= LevelSkyConstants.SkyObjectMinDepth)
        {
            projection = new(0, 0, false);
            return true;
        }

        if (!TryProjectPoint(rotated.First, 0, rotated.Second, out var screenPt))
        {
            projection = default;
            return false;
        }

        projection = new((ushort)(screenPt.ScreenX + state.Clip.ViewCenterX), (ushort)horizonY, true);
        return true;
    }

    private ushort ReadTrigSin(ushort angle) => (ushort)content.Catalog.TrigTables.Sine[angle & LevelSkyConstants.AngleMask];

    private ushort ReadTrigCos(ushort angle) => (ushort)content.Catalog.TrigTables.Cosine[angle & LevelSkyConstants.AngleMask];
}
