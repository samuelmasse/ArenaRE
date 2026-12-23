namespace ArenaRE;

/// <summary>Pure magic scaling formulas, projectile trig, area footprint checks, and formatting helpers.</summary>
public static class LevelMagicRules
{
    private static readonly byte[] ExplosionFrameCounts = [12, 12, 16, 10, 14, 12, 14, 14, 12, 9, 12, 12];

    /// <summary>Returns the detonation animation tick lifetime for explosion flat index <paramref name="explosionFlat"/>.</summary>
    public static byte GetExplosionLifeTicks(int explosionFlat) =>
        (uint)explosionFlat < (uint)ExplosionFrameCounts.Length
            ? (byte)(ExplosionFrameCounts[explosionFlat] - 1)
            : (byte)6;

    /// <summary>Computes <c>casterLevel / spell.Divisors[slot]</c>, returning <c>null</c> on zero divisor.</summary>
    public static int? ScaleCasterLevel(SpellDefinition spell, int slot, int casterLevel)
    {
        var divisor = spell.Divisors[slot];
        return divisor == 0 ? null : casterLevel / divisor;
    }

    /// <summary>Computes <c>(ushort)((casterLevel / spell.Divisors[slot]) * spell.BaseMax[slot])</c>.</summary>
    public static ushort? ComputeScaledPerLevel(SpellDefinition spell, int slot, int casterLevel)
    {
        var scaled = ScaleCasterLevel(spell, slot, casterLevel);
        return scaled == null ? null : (ushort)(scaled.Value * spell.BaseMax[slot]);
    }

    /// <summary>Computes scaled spell duration in minutes for <paramref name="spell"/> slot <paramref name="slot"/>.</summary>
    public static ushort? ComputeSpellDuration(SpellDefinition spell, int slot, int casterLevel)
    {
        var divisor = spell.PerLevelMin[slot];

        if (divisor == 0)
            return null;

        var steps = (ushort)(casterLevel / divisor);
        var baseDur = spell.Durations[slot];
        return (ushort)(steps * baseDur + baseDur);
    }

    /// <summary>Rolls a uniform base amount in <c>[BaseMin[slot], BaseMax[slot] + 1)</c>.</summary>
    public static ushort RollBaseAmount(ArenaRng rng, SpellDefinition spell, int slot) =>
        rng.Range(spell.BaseMin[slot], spell.BaseMax[slot] + 1);

    /// <summary>Rolls <c>[PerLevelMin[slot], PerLevelMax[slot] + 1)</c> multiplied by scaled caster level.</summary>
    public static (ushort Amount, ushort HighWord)? RollScaledAmount(
        ArenaRng rng, SpellDefinition spell, int slot, int casterLevel)
    {
        var rolled = rng.Range(spell.PerLevelMin[slot], spell.PerLevelMax[slot] + 1);
        var scaled = ScaleCasterLevel(spell, slot, casterLevel);

        if (scaled == null)
            return null;

        var product = (uint)scaled.Value * rolled;
        return ((ushort)(product & 0xFFFFu), (ushort)(product >> 16));
    }

    /// <summary>Computes negated rolled damage <c>-(baseRoll + scaledRoll)</c>.</summary>
    public static ushort? RollNegatedAmount(ArenaRng rng, SpellDefinition spell, int slot, int casterLevel)
    {
        var baseRoll = RollBaseAmount(rng, spell, slot);
        var scaledRoll = RollScaledAmount(rng, spell, slot, casterLevel);

        if (scaledRoll == null)
            return null;

        var total = (ushort)(scaledRoll.Value.Amount + baseRoll);
        return (ushort)(0u - total);
    }

    /// <summary>Builds start parameters for a damage-over-time or drain-over-time spell slot.</summary>
    public static MagicEffectStartParams? BuildDotEffectParams(
        ArenaRng rng, SpellDefinition spell, int slot, int casterLevel)
    {
        var baseRoll = RollBaseAmount(rng, spell, slot);
        var scaledRoll = RollScaledAmount(rng, spell, slot, casterLevel);

        if (scaledRoll == null)
            return null;

        var amount = (ushort)(0u - (ushort)(scaledRoll.Value.Amount + baseRoll));
        return new(amount, 1, spell.Durations[slot], scaledRoll.Value.HighWord, ActiveEffectSlot.PhaseBFreeAtOnce);
    }

    /// <summary>Rolls 0..99 percentage using <paramref name="rng"/>.</summary>
    public static ushort RollPercent(ArenaRng rng) => (ushort)(rng.Next() % 100u);

    /// <summary>Rolls disease timing schedule: 3..17 days for timed diseases, else endless daily.</summary>
    public static MagicDiseaseTiming RollDiseaseTiming(ArenaRng rng, ReadOnlySpan<byte> timedIds, byte diseaseKindId)
    {
        for (var i = 0; i < timedIds.Length; i++)
        {
            if (timedIds[i] == diseaseKindId)
            {
                var days = rng.Range(LevelMagicConstants.DiseaseMinDays, LevelMagicConstants.DiseaseMaxDaysExclusive);
                return new(
                    LevelMagicConstants.MinutesPerDay,
                    (ushort)(days * LevelMagicConstants.MinutesPerDay),
                    1,
                    ActiveEffectSlot.PhaseBFreeAtOnce,
                    true);
            }
        }

        return new(
            LevelMagicConstants.MinutesPerDay,
            LevelMagicConstants.MinutesPerDay,
            1,
            ActiveEffectSlot.PhaseBEndlessA,
            false);
    }

    /// <summary>Returns whether two <see cref="MagicSpellTarget"/> handles address the same target.</summary>
    public static bool TargetsEqual(MagicSpellTarget a, MagicSpellTarget b) =>
        a.IsPlayer == b.IsPlayer && (a.IsPlayer || a.Actor == b.Actor);

    /// <summary>Computes octagonal approximate horizontal distance between two 3D world positions.</summary>
    public static int ApproxDist(Vec3i a, Vec3i b)
    {
        var dx = Math.Abs(a.X - b.X);
        var dy = Math.Abs(a.Y - b.Y);
        return Math.Max(dx, dy) + (Math.Min(dx, dy) >> 2);
    }

    /// <summary>Tests whether (<paramref name="targetTx"/>, <paramref name="targetTy"/>) lies in the 21-tile area footprint.</summary>
    public static bool IsInAreaFootprint(
        ReadOnlySpan<short> areaOffsets, int centerTx, int centerTy, int targetTx, int targetTy)
    {
        var centerPacked = (centerTy << 8) + (centerTx << 1);
        var targetPacked = (targetTy << 8) + (targetTx << 1);

        for (var i = 0; i < areaOffsets.Length; i++)
        {
            if ((ushort)(centerPacked + areaOffsets[i]) == (ushort)targetPacked)
                return true;
        }

        return false;
    }

    /// <summary>Computes Q15 sine step for doubled heading <paramref name="headingX2"/>.</summary>
    public static int TrigStepSin(ReadOnlySpan<short> sineTable, ushort headingX2, int step)
    {
        var idx = (headingX2 >> 1) & 0x01FF;
        return (sineTable[idx] * step) >> 16;
    }

    /// <summary>Computes Q15 cosine step for doubled heading <paramref name="headingX2"/>.</summary>
    public static int TrigStepCos(ReadOnlySpan<short> cosineTable, ushort headingX2, int step)
    {
        var idx = (headingX2 >> 1) & 0x01FF;
        return (cosineTable[idx] * step) >> 16;
    }

    /// <summary>Computes projectile per-tick velocity vector for doubled heading <paramref name="headingX2"/>.</summary>
    public static Vec3i ComputeProjectileVelocity(
        ReadOnlySpan<short> sineTable, ReadOnlySpan<short> cosineTable, ushort headingX2) =>
        new(
            TrigStepSin(sineTable, headingX2, LevelMagicConstants.ProjectileHalfStep * 2),
            TrigStepCos(cosineTable, headingX2, LevelMagicConstants.ProjectileHalfStep * 2),
            0);

    /// <summary>Computes integer 0..511 heading from source to destination world coordinates.</summary>
    public static int ComputeTravelHeading(int fromX, int fromY, int toX, int toY)
    {
        var dx = toX - fromX;
        var quadrant = 0;

        if (dx < 0)
        {
            quadrant = 1;
            dx = -dx;
        }

        var dy = toY - fromY;

        if (dy < 0)
        {
            quadrant |= 2;
            dy = -dy;
        }

        int angle;

        if (dx <= dy)
            angle = (dx * 0x40) / (dy == 0 ? 1 : dy);
        else
            angle = 0x7F - ((dy * 0x40) / (dx == 0 ? 1 : dx));

        if ((quadrant & 2) != 0)
            angle = 0xFF - angle;

        if ((quadrant & 1) != 0)
            angle = 0x1FF - angle;

        return angle & 0x01FF;
    }

    /// <summary>Appends enchantment attribute bonus or remaining uses to an item inspection description.</summary>
    public static void AppendEnchantmentDescription(StringBuilder sb, in InventoryItem item)
    {
        if ((item.DosCategory != InventoryItem.DosCategoryAccessory && item.IsUnidentified)
            || !item.IsEnchanted
            || item.Enchant.Suffix == InventoryItem.EnchantNone)
        {
            return;
        }

        if (item.Enchant.TargetAttr < WorldPlayer.AttributeCount)
        {
            var bonus = item.DosCategory == InventoryItem.DosCategoryAccessory ? item.RawType * 5 + 10 : 10;
            var attrName = ((PlayerAttribute)item.Enchant.TargetAttr).ToString();
            sb.Append(CultureInfo.InvariantCulture, $"+{bonus} to {attrName}\r");
            return;
        }

        if (!item.IsArtifact)
            sb.Append(CultureInfo.InvariantCulture, $"{item.Durability.Condition / 15} use(s) left...\r");
    }

    /// <summary>Replaces the first two <c>%s</c> placeholders in <paramref name="fmt"/>.</summary>
    public static string ReplaceFirstTwoPercentS(string fmt, string first, string second)
    {
        var p1 = fmt.IndexOf("%s", StringComparison.Ordinal);

        if (p1 < 0)
            return fmt;

        var after1 = string.Concat(fmt.AsSpan(0, p1), first, fmt.AsSpan(p1 + 2));
        var p2 = after1.IndexOf("%s", StringComparison.Ordinal);
        return p2 < 0 ? after1 : string.Concat(after1.AsSpan(0, p2), second, after1.AsSpan(p2 + 2));
    }
}
