namespace ArenaRE;

/// <summary>Pure sorting, octagonal distance, greeting ID selection, and theft roll helpers for NPC dialogue.</summary>
public static class LevelNpcTalkRules
{
    /// <summary>First-time street townsperson greeting template ID.</summary>
    public const int TextTownspersonGreetFirst = 0x0064;
    /// <summary>Repeat street townsperson greeting template ID.</summary>
    public const int TextTownspersonGreetAgain = 0x0073;
    /// <summary>First-time building flat patron base greeting template ID.</summary>
    public const int TextFlatGreetFirst = 0x0066;
    /// <summary>Repeat building flat patron base greeting template ID.</summary>
    public const int TextFlatGreetAgain = 0x0075;
    /// <summary>Sentinel word for absent distance or empty slot.</summary>
    public const ushort InvalidSentinel = 0xFFFF;
    /// <summary>Initial distance sentinel for city gate scan.</summary>
    public const ushort GateSearchInitDist = 0x4E20;
    /// <summary>Initial distance sentinel for place and wilderness block scans.</summary>
    public const ushort PlaceSearchInitDist = 0x03E8;
    /// <summary>Number of base <c>Where is...</c> categories.</summary>
    public const int WhereIsBaseItemCount = 9;
    /// <summary>Number of indoor patron flat types.</summary>
    public const int PeopleFlatCount = 16;

    /// <summary>Byte-wise NUL-terminated ASCII string comparison matching classic place sorting.</summary>
    public static ushort CompareCStrSignedDiff(string first, string second)
    {
        var len2WithNul = second.Length + 1;

        for (var i = 0; i < len2WithNul; i++)
        {
            var b1 = i < first.Length ? (byte)first[i] : (byte)0;
            var b2 = i < second.Length ? (byte)second[i] : (byte)0;

            if (b1 != b2)
            {
                var diff = (byte)(b1 - b2);
                return (diff & 0x80) != 0 ? (ushort)1 : (ushort)0xFFFF;
            }
        }

        return 0;
    }

    /// <summary>Sorts place names alphabetically and returns the sorted labels plus original-index permutation.</summary>
    public static (string[] SortedNames, int[] Permutation) SortPackedNames(
        IReadOnlyList<string> names,
        bool fixOneNameSorted)
    {
        var count = names.Count;
        var sorted = new string[count];

        for (var i = 0; i < count; i++)
            sorted[i] = names[i];

        if (count <= 1)
        {
            var singlePerm = new int[count];

            if (count == 1)
                singlePerm[0] = fixOneNameSorted ? 0 : -1;

            return (sorted, singlePerm);
        }

        var perm = new int[count];

        for (var i = 0; i < count; i++)
            perm[i] = i;

        for (var outer = 0; outer < count - 1; outer++)
        {
            for (var inner = outer + 1; inner < count; inner++)
            {
                var cmp = CompareCStrSignedDiff(sorted[outer], sorted[inner]);

                if ((short)cmp < 0)
                {
                    (sorted[outer], sorted[inner]) = (sorted[inner], sorted[outer]);
                    (perm[outer], perm[inner]) = (perm[inner], perm[outer]);
                }
            }
        }

        return (sorted, perm);
    }

    /// <summary>Selects the first or repeat greeting template ID for street townsfolk or indoor patrons.</summary>
    public static ushort SelectGreetingTextId(
        bool isStreetTownsfolk,
        ref bool hasGreetedFlag,
        int flatKind,
        bool playerIsFemale,
        NpcFlatGreetingSpec[] flatGreetings,
        out SubjectGender subjectGender)
    {
        if (isStreetTownsfolk)
        {
            subjectGender = SubjectGender.Male;

            if (hasGreetedFlag)
                return TextTownspersonGreetAgain;

            hasGreetedFlag = true;
            return TextTownspersonGreetFirst;
        }

        var idx = Math.Clamp(flatKind, 0, Math.Max(0, flatGreetings.Length - 1));
        var spec = (uint)idx < (uint)flatGreetings.Length ? flatGreetings[idx] : default;
        subjectGender = spec.GenderByte != 0 ? SubjectGender.Female : SubjectGender.Male;
        ushort textId = TextFlatGreetAgain;

        if (!hasGreetedFlag)
        {
            hasGreetedFlag = true;
            textId = TextFlatGreetFirst;
        }

        if (spec.TextOffset == 0 && playerIsFemale)
            textId = (ushort)(textId - 1);

        return (ushort)(textId + spec.TextOffset);
    }

    /// <summary>Computes Arena's octagonal tile distance using 16-bit wrapping deltas.</summary>
    public static ushort SquaresBetweenTiles(int fromTileX, int fromTileY, int toTileX, int toTileY) =>
        ApproxDistanceUnsigned16((ushort)(toTileX - fromTileX), (ushort)(toTileY - fromTileY));

    /// <summary>Computes unsigned 16-bit octagonal distance <c>max(|dx|, |dy|) + (min(|dx|, |dy|) &gt;&gt; 2)</c>.</summary>
    public static ushort ApproxDistanceUnsigned16(ushort dx, ushort dy)
    {
        var absX = (short)dx < 0 ? (ushort)(0u - dx) : dx;
        var absY = (short)dy < 0 ? (ushort)(0u - dy) : dy;
        var max = absX >= absY ? absX : absY;
        var min = absX >= absY ? absY : absX;
        return (ushort)(max + (min >> 2));
    }

    /// <summary>Scans city gate world positions using strict <c>&lt;</c> comparison (first equal tie wins).</summary>
    public static int ScanNearestCityGateIndex(int playerWorldX, int playerWorldY, ReadOnlySpan<Vec2i> gateWorldCoords)
    {
        ushort bestDist = GateSearchInitDist;
        var bestIdx = -1;

        for (var i = 0; i < gateWorldCoords.Length; i++)
        {
            var dx = (ushort)(playerWorldX - gateWorldCoords[i].X);
            var dy = (ushort)(playerWorldY - gateWorldCoords[i].Y);
            var dist = ApproxDistanceUnsigned16(dx, dy);

            if (dist < bestDist)
            {
                bestDist = dist;
                bestIdx = i;
            }
        }

        return bestIdx;
    }

    /// <summary>Scans city buildings using non-strict <c>&lt;=</c> comparison (last equal tie wins).</summary>
    public static int ScanNearestBuildingIndex(
        int playerTileX,
        int playerTileY,
        IReadOnlyList<CityBuildingInfo> candidates)
    {
        ushort bestDist = PlaceSearchInitDist;
        var bestIdx = -1;

        for (var i = 0; i < candidates.Count; i++)
        {
            var dx = (ushort)((candidates[i].Tile.X & 0xFF) - playerTileX);
            var dy = (ushort)((candidates[i].Tile.Y & 0xFF) - playerTileY);
            var dist = ApproxDistanceUnsigned16(dx, dy);

            if (dist <= bestDist)
            {
                bestDist = dist;
                bestIdx = i;
            }
        }

        return bestIdx;
    }

    /// <summary>Rolls whether a failed pickpocket or lockpick attempt is witnessed.</summary>
    public static bool RollTheftWitnessed(int chance, ArenaRng rng)
    {
        var threshold = (ushort)(100 - chance);
        var roll = (ushort)(rng.Next() % 100u);
        return roll < threshold;
    }

    /// <summary>Rolls the default lockpick/pickpocket check using Intelligence, Agility, class divisor, and level.</summary>
    public static (bool Succeeded, int Chance) RollLockpickDefault(
        AppArenaContent content,
        ArenaRng rng,
        WorldPlayer player,
        byte lockLevel)
    {
        var effectiveLock = Math.Max(1, (int)lockLevel);
        var lockScaled = (uint)(effectiveLock * 100);
        var attrSum = player.Attributes.Attrs256[(int)PlayerAttribute.Intelligence]
            + player.Attributes.Attrs256[(int)PlayerAttribute.Agility];
        var scaled = ArenaRng.Scale256ToPercentSigned(attrSum);
        var divisors = content.Catalog.Tables.Items.ClassLockpickDivisors;
        var clsIdx = Math.Clamp(player.Identity.ClassIndex, 0, Math.Max(0, divisors.Length - 1));
        var divisor = (uint)clsIdx < (uint)divisors.Length ? Math.Max(1, (int)divisors[clsIdx]) : 8;
        var baseSkill = Math.Max(0, scaled / divisor) & 0xFF;
        var prodLo = (ushort)(baseSkill * Math.Max(1, player.Identity.Level + 1));
        var rawChance = (uint)prodLo * 100u / lockScaled;
        var chance = Math.Clamp((int)(short)(rawChance & 0xFFFFu), 0, 100);
        var roll = (int)(rng.Next() % 100u);
        return (roll <= chance, chance);
    }

    /// <summary>Safely retrieves element <paramref name="index"/> from <paramref name="list"/>, or empty string.</summary>
    public static string GetStringAt(string[]? list, int index) =>
        list != null && (uint)index < (uint)list.Length ? list[index] : string.Empty;
}
