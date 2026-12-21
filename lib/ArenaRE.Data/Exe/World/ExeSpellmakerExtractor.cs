namespace ArenaRE;

/// <summary>Extracts typed Spellmaker effect specs, visual form templates, and text strings from the executable.</summary>
public class ExeSpellmakerExtractor
{
    private const ushort DgroupEffectKindLists = 0x5426;
    private const ushort DgroupEffectDescTable = 0x5471;
    private const ushort DgroupEffectLowestTargetTable = 0x54A3;
    private const ushort DgroupEffectCostFactorTable = 0x54D5;
    private const ushort DgroupEffectFormTable = 0x5507;
    private const ushort DgroupFormSubTableEffect0 = 0x5543;
    private const ushort DgroupSubKindList3 = 0x5561;
    private const ushort DgroupFormSubTableAlt = 0x55A3;
    private const ushort DgroupFormSubTableZero = 0x55BE;
    private const ushort DgroupSubKindList8 = 0x55CD;
    private const ushort DgroupKindListSpecialA = 0x563A;
    private const ushort DgroupKindListSpecialB = 0x5652;
    private const ushort DgroupEffectKindCounts = 0x56F5;
    private const ushort DgroupFormDescriptorTable = 0x57A2;
    private const ushort DgroupFormCostFnTable = 0x57C4;
    private const ushort DgroupFormImgFmtPlain = 0x583B;
    private const ushort DgroupFormImgFmtAlt = 0x5846;
    private const ushort DgroupSpellmkrTextFile = 0x5866;
    private const ushort DgroupDescStrFlag80Clear = 0x5875;
    private const ushort DgroupDescStrFlag80Set = 0x5888;
    private const ushort DgroupDescStrFlag40Clear = 0x5898;
    private const ushort DgroupDescStrFlag40Set = 0x589F;
    private const ushort DgroupDescStrFlag100Set = 0x58A5;
    private const ushort DgroupCostFactorPoolBase = 0x58B7;
    private const ushort DgroupEffectsMenuTitle = 0x59A1;
    private const ushort DgroupEffectsMenuEntries = 0x59B5;
    private const ushort DgroupMsgInscribed = 0x5A1E;
    private const ushort DgroupMsgNoGold = 0x5A4F;
    private const ushort DgroupMsgNoRoom = 0x5A8A;
    private const ushort DgroupMsgNeedName = 0x5AAB;
    private const ushort DgroupMsgNeedEffect = 0x5AC6;
    private const int TotalEffectTypes = 25;
    private const int VisualFormCount = 17;
    private const ushort FormHeaderBytes = 18;
    private const ushort FormControlBytes = 18;

    /// <summary>Extracts <see cref="SpellmakerCatalog"/> from <paramref name="image"/>.</summary>
    public SpellmakerCatalog Extract(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var effects = new SpellmakerEffectSpec[TotalEffectTypes];

        for (var i = 0; i < TotalEffectTypes; i++)
            effects[i] = ExtractEffect(image, i);

        var forms = new SpellmakerFormTemplate[VisualFormCount];

        for (var i = 0; i < VisualFormCount; i++)
            forms[i] = ExtractForm(image, i);

        var sub3 = image.ReadNullSeparatedStrings(dg, DgroupSubKindList3, 3);
        var sub8 = image.ReadNullSeparatedStrings(dg, DgroupSubKindList8, 8);
        var specialA = image.ReadNullSeparatedStrings(dg, DgroupKindListSpecialA, 3);
        return new(effects, forms, sub3, sub8, specialA, ExtractStrings(image));
    }

    private SpellmakerEffectSpec ExtractEffect(AcdImage image, int effectId)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var x2 = (ushort)(effectId << 1);
        var kindList = image.ReadU16(dg, (ushort)(DgroupEffectKindLists + x2));
        var kindCount = kindList == 0 ? 0 : (int)image.ReadU16(dg, (ushort)(DgroupEffectKindCounts + x2));
        var kindKind = kindList == 0
            ? SpellmakerKindListKind.None
            : kindList == DgroupKindListSpecialA
                ? SpellmakerKindListKind.SpecialA
                : kindList == DgroupKindListSpecialB
                    ? SpellmakerKindListKind.SpecialB
                    : SpellmakerKindListKind.Standard;
        var kindNames = kindCount > 0 ? image.ReadNullSeparatedStrings(dg, kindList, kindCount) : [];
        var spanCount = Math.Max(1, kindCount);
        var descIds = ExtractDescIds(image, x2, spanCount);
        var factors = ExtractCostFactors(image, x2, spanCount);
        var (lowestDirect, lowestByAlt) = ExtractLowestTarget(image, x2, Math.Max(spanCount, 16));
        var (formDirect, formsByKind) = ExtractFormBytes(image, effectId, spanCount);
        return new(kindKind, kindNames, descIds, factors, lowestDirect, lowestByAlt, formDirect, formsByKind);
    }

    private ushort[] ExtractDescIds(AcdImage image, ushort effectX2, int count)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var raw = image.ReadU16(dg, (ushort)(DgroupEffectDescTable + effectX2));

        if (raw < 0x32)
            return [raw];

        var ids = new ushort[count];

        for (var k = 0; k < count; k++)
            ids[k] = image.ReadU8(dg, (ushort)(raw + k));

        return ids;
    }

    private Vec3u16[] ExtractCostFactors(AcdImage image, ushort effectX2, int count)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var raw = image.ReadU16(dg, (ushort)(DgroupEffectCostFactorTable + effectX2));

        if (raw < DgroupFormSubTableEffect0)
            return [ReadFactorTriple(image, raw)];

        var triples = new Vec3u16[count];

        for (var k = 0; k < count; k++)
        {
            var entryOff = image.ReadU16(dg, (ushort)(raw + (k << 1)));
            triples[k] = ReadFactorTriple(image, entryOff);
        }

        return triples;
    }

    private Vec3u16 ReadFactorTriple(AcdImage image, ushort factorOff)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var src = (ushort)(factorOff + DgroupCostFactorPoolBase);
        return new(image.ReadU16(dg, src), image.ReadU16(dg, (ushort)(src + 2)), image.ReadU16(dg, (ushort)(src + 4)));
    }

    private (ushort Direct, ushort[] ByAlt) ExtractLowestTarget(AcdImage image, ushort effectX2, int count)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var raw = image.ReadU16(dg, (ushort)(DgroupEffectLowestTargetTable + effectX2));

        if (raw <= 5 || raw == 0xFFFF)
            return (raw, []);

        var table = new ushort[count];

        for (var k = 0; k < count; k++)
            table[k] = (ushort)(short)(sbyte)image.ReadU8(dg, (ushort)(raw + k));

        return (raw, table);
    }

    private (byte Direct, byte[] ByKind) ExtractFormBytes(AcdImage image, int effectId, int count)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var formByte = image.ReadU8(dg, (ushort)(DgroupEffectFormTable + effectId));

        if (formByte is not (0 or 0xFF or 0xFE))
            return (formByte, []);

        var subTable = formByte == 0
            ? DgroupFormSubTableZero
            : effectId == 0 ? DgroupFormSubTableEffect0 : DgroupFormSubTableAlt;
        return (formByte, image.ReadBytes(dg, subTable, count));
    }

    private SpellmakerFormTemplate ExtractForm(AcdImage image, int formIndex)
    {
        const ushort dg = AcdImage.DgroupSegment;
        const ushort dt = AcdImage.DataSegment;
        var tableOff = (ushort)(formIndex << 1);
        var costFn = image.ReadU16(dg, (ushort)(DgroupFormCostFnTable + tableOff));
        var formOff = image.ReadU16(dg, (ushort)(DgroupFormDescriptorTable + tableOff));
        var ctrlCount = image.ReadU16(dt, (ushort)(formOff + 4));
        var costPos = new Vec2u16(image.ReadU16(dt, (ushort)(formOff + 6)), image.ReadU16(dt, (ushort)(formOff + 8)));
        var doneMin = new Vec2i(image.ReadU16(dt, (ushort)(formOff + 10)), image.ReadU16(dt, (ushort)(formOff + 12)));
        var doneMax = new Vec2i(image.ReadU16(dt, (ushort)(formOff + 14)), image.ReadU16(dt, (ushort)(formOff + 16)));
        var controls = new SpellmakerControlSpec[ctrlCount];

        for (var idx = 0; idx < ctrlCount; idx++)
        {
            var off = (ushort)(formOff + FormHeaderBytes + idx * FormControlBytes);
            controls[idx] = new(
                idx,
                new(image.ReadU16(dt, off), image.ReadU16(dt, (ushort)(off + 2))),
                new(image.ReadU16(dt, (ushort)(off + 4)), image.ReadU16(dt, (ushort)(off + 6))),
                image.ReadI16(dt, (ushort)(off + 8)),
                image.ReadU16(dt, (ushort)(off + 10)),
                image.ReadU16(dt, (ushort)(off + 12)),
                image.ReadI16(dt, (ushort)(off + 14)),
                image.ReadU16(dt, (ushort)(off + 16)));
        }

        return new(costFn, costPos, new(doneMin, doneMax), controls);
    }

    private SpellmakerStrings ExtractStrings(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var desc = new SpellmakerDescStrings(
            image.ReadCString(dg, DgroupFormImgFmtPlain),
            image.ReadCString(dg, DgroupFormImgFmtAlt),
            image.ReadCString(dg, DgroupSpellmkrTextFile),
            image.ReadCString(dg, DgroupDescStrFlag80Clear),
            image.ReadCString(dg, DgroupDescStrFlag80Set),
            image.ReadCString(dg, DgroupDescStrFlag40Clear),
            image.ReadCString(dg, DgroupDescStrFlag40Set),
            image.ReadCString(dg, DgroupDescStrFlag100Set));
        var msgs = new SpellmakerMessages(
            image.ReadCString(dg, DgroupMsgInscribed),
            image.ReadCString(dg, DgroupMsgNoGold),
            image.ReadCString(dg, DgroupMsgNoRoom),
            image.ReadCString(dg, DgroupMsgNeedName),
            image.ReadCString(dg, DgroupMsgNeedEffect));
        var effectEntries = image.ReadNearPtrStrings(dg, DgroupEffectsMenuEntries, 3);

        for (var i = 0; i < effectEntries.Length; i++)
            effectEntries[i] = effectEntries[i].TrimEnd('\r', '\n');

        var effectsMenu = new ShopMenuOptions(
            image.ReadCString(dg, DgroupEffectsMenuTitle).TrimEnd('\r', '\n'),
            effectEntries);
        return new(desc, msgs, effectsMenu);
    }
}
