namespace ArenaRE;

/// <summary>Pure paperdoll equipment frame indexing, material palette remapping, and AC drawing helpers.</summary>
public static class ClassicPaperdollMath
{
    private const int ArmorLocationCount = 7;
    private const int ShieldBaseTypeMin = 7;
    private const byte ArmorShadowColor = 0x8A;
    private const byte ArmorForegroundColor = 0xC3;

    /// <summary>Resolves the 0EQUIP/1EQUIP frame index and armor weight class for <paramref name="item"/>.</summary>
    public static int ResolveEquipFrameIndex(PaperdollEquipEntry item, out int armorKind)
    {
        armorKind = 0;

        if (item.IsWeapon)
            return Math.Clamp((int)item.SubType, 0, 17);

        var baseType = Math.Clamp((int)item.SubType, 0, 10);

        if (baseType >= ShieldBaseTypeMin)
            return 18 + baseType;

        armorKind = Math.Clamp((int)item.ArmorKind, 0, 2);
        var frame = baseType;

        if (armorKind != 0)
        {
            frame += 11;

            if (armorKind != 1)
                frame += 7;
        }

        return frame + 18;
    }

    /// <summary>Draws an enchanted paperdoll equipment frame remapped to its material color ramp.</summary>
    public static void DrawRecoloredDollItem(
        ClassicFramebuffer fb, ImgGraphic frame, byte material, PaperdollCatalog tables)
    {
        Span<byte> lut = stackalloc byte[256];

        for (var i = 0; i < 256; i++)
            lut[i] = (byte)i;

        var bases = tables.MaterialColorBases;
        var mat = Math.Clamp((int)material, 0, bases.Length - 1);
        var baseIdx = bases[mat];

        if (mat == 2)
        {
            for (var k = 0; k < 7; k++)
                lut[0xEE + k] = (byte)(baseIdx + k);

            for (var k = 0; k < 5; k++)
                lut[0xF5 + k] = (byte)(0x80 + k);
        }
        else
        {
            for (var k = 0; k < 13; k++)
                lut[0xEE + k] = (byte)(baseIdx + k);
        }

        BlitRemapped(fb, frame.Pixels, frame.Size, frame.Offset, lut);
    }

    /// <summary>Remaps every pixel inside the specified framebuffer rectangle using <paramref name="lut"/>.</summary>
    public static void RemapFramebufferRect(
        ClassicFramebuffer fb, int rectX, int rectY, int rectW, int rectH, ReadOnlySpan<byte> lut)
    {
        var dst = fb.Pixels;
        var startX = Math.Max(0, rectX);
        var startY = Math.Max(0, rectY);
        var endX = Math.Min(ClassicFramebuffer.Width, rectX + rectW);
        var endY = Math.Min(ClassicFramebuffer.Height, rectY + rectH);

        for (var y = startY; y < endY; y++)
        {
            var row = y * ClassicFramebuffer.Width;

            for (var x = startX; x < endX; x++)
                dst[row + x] = lut[dst[row + x]];
        }
    }

    /// <summary>Draws the 7 body-location armor class numbers with drop shadow onto the character sheet.</summary>
    public static void DrawPlayerArmorClass(
        ClassicFramebuffer fb,
        ArenaFont font,
        bool isFemale,
        ReadOnlySpan<int> armorClasses,
        PaperdollCatalog tables)
    {
        var positions = isFemale ? tables.ArmorClassPositionsFemale : tables.ArmorClassPositionsMale;

        for (var pass = 0; pass < 2; pass++)
        {
            var color = pass == 0 ? ArmorShadowColor : ArmorForegroundColor;
            var shiftLeft = pass == 0 ? 0 : 1;

            for (var loc = 0; loc < ArmorLocationCount; loc++)
            {
                var acVal = (sbyte)(armorClasses[loc] & 0xFF);
                var label = acVal < 0
                    ? acVal.ToString(CultureInfo.InvariantCulture)
                    : $"+{acVal.ToString(CultureInfo.InvariantCulture)}";
                var pos = positions[loc];
                fb.DrawText(font, label, new(pos.X - shiftLeft, pos.Y), color);
            }
        }
    }

    /// <summary>Returns whether any equipped non-weapon armor entry matches <paramref name="armorSubType"/>.</summary>
    public static bool HasEquippedArmorSlot(ReadOnlySpan<PaperdollEquipEntry> equipped, int armorSubType)
    {
        for (var i = 0; i < equipped.Length; i++)
        {
            if (!equipped[i].IsWeapon && !equipped[i].IsAccessory && equipped[i].SubType == armorSubType)
                return true;
        }

        return false;
    }

    private static void BlitRemapped(
        ClassicFramebuffer fb, ReadOnlySpan<byte> src, Vec2i size, Vec2i pos, ReadOnlySpan<byte> lut)
    {
        var dst = fb.Pixels;
        var startX = Math.Max(0, pos.X);
        var startY = Math.Max(0, pos.Y);
        var endX = Math.Min(ClassicFramebuffer.Width, pos.X + size.X);
        var endY = Math.Min(ClassicFramebuffer.Height, pos.Y + size.Y);

        for (var y = startY; y < endY; y++)
        {
            var srcRow = (y - pos.Y) * size.X - pos.X;
            var dstRow = y * ClassicFramebuffer.Width;

            for (var x = startX; x < endX; x++)
            {
                var px = src[srcRow + x];

                if (px != 0)
                    dst[dstRow + x] = lut[px];
            }
        }
    }
}
