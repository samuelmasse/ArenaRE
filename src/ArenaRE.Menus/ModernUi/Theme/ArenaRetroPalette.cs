namespace ArenaRE;

/// <summary>Canonical 1994 Arena retro 2D colors and palette ramps shared across Modern UI screens.</summary>
public static class ArenaRetroPalette
{
    private static readonly Vec4u8[] OpGraniteColors =
    [
        new(11, 12, 18, 255), new(15, 17, 24, 255), new(20, 22, 31, 255), new(26, 29, 40, 255),
        new(34, 38, 51, 255), new(43, 48, 63, 255), new(54, 60, 77, 255), new(66, 72, 90, 255),
    ];

    private static readonly Vec4u8[] BtnSlateColors =
    [
        new(24, 26, 35, 255), new(30, 33, 43, 255), new(36, 40, 51, 255), new(43, 47, 59, 255),
        new(51, 56, 69, 255), new(60, 65, 79, 255), new(70, 75, 90, 255),
    ];

    private static readonly Vec4u8[] BtnGoldSelectedColors =
    [
        new(48, 36, 13, 255), new(59, 44, 16, 255), new(71, 54, 19, 255),
        new(84, 64, 23, 255), new(98, 75, 27, 255), new(112, 86, 32, 255),
    ];

    private static readonly Vec4u8[] GoldPlaqueColors =
    [
        new(182, 126, 16, 255), new(200, 144, 20, 255), new(216, 162, 26, 255),
        new(230, 179, 36, 255), new(241, 196, 50, 255), new(249, 212, 70, 255),
    ];

    private static readonly Vec4u8[] IndigoMarbleColors =
    [
        new(22, 20, 33, 255), new(26, 24, 39, 255), new(30, 28, 45, 255),
        new(35, 32, 52, 255), new(41, 38, 60, 255), new(48, 44, 69, 255),
    ];

    private static readonly Vec4u8[] TealMarbleColors =
    [
        new(5, 14, 18, 255), new(8, 22, 27, 255), new(12, 32, 39, 255), new(17, 44, 52, 255),
        new(23, 58, 67, 255), new(31, 74, 84, 255), new(40, 90, 100, 255),
    ];

    private static readonly Vec4u8[] InvDarkStoneColors =
    [
        new(17, 17, 20, 255), new(24, 24, 28, 255), new(32, 33, 37, 255), new(41, 42, 47, 255),
        new(51, 52, 58, 255), new(62, 63, 70, 255), new(73, 74, 82, 255),
    ];

    private static readonly Vec4u8[] ParchmentColors =
    [
        new(148, 110, 66, 255), new(158, 119, 73, 255), new(167, 127, 80, 255),
        new(176, 136, 87, 255), new(184, 144, 94, 255), new(192, 152, 101, 255),
    ];

    /// <summary>Solid black 2D pixel outline color.</summary>
    public static readonly Vec4 Black = new(0f, 0f, 0f, 1f);
    /// <summary>Dimmed live-3D backdrop tint behind full-screen Modern modals.</summary>
    public static readonly Vec4 ModalDim = new(0.024f, 0.024f, 0.039f, 0.56f);
    /// <summary>Primary warm gold label and button text color.</summary>
    public static readonly Vec4 GoldText = new(0.941f, 0.761f, 0.235f, 1f);
    /// <summary>Classic Arena <c>PAL.COL[0x60]</c> yellow (<c>#E7D700</c>) for message boxes, story prose, and dialogue.</summary>
    public static readonly Vec4 ClassicYellow = new(0.906f, 0.843f, 0.000f, 1f);
    /// <summary>Bright yellow-gold header and active title color.</summary>
    public static readonly Vec4 BrightGold = new(1f, 0.918f, 0.278f, 1f);
    /// <summary>Focused button and selected row pale gold text color.</summary>
    public static readonly Vec4 FocusText = new(1f, 0.965f, 0.729f, 1f);
    /// <summary>Secondary muted warm-parchment label color.</summary>
    public static readonly Vec4 MutedGold = new(0.847f, 0.776f, 0.596f, 1f);
    /// <summary>Subtle dimmed older log message gold color.</summary>
    public static readonly Vec4 DimLogGold = new(0.710f, 0.616f, 0.388f, 1f);
    /// <summary>Classic Arena floating narrative warm amber-orange text color.</summary>
    public static readonly Vec4 NarrativeAmber = new(0.973f, 0.745f, 0.314f, 1f);
    /// <summary>Classic Arena top-center HUD alert red (palette 0x9F: enemy sightings, combat, locks).</summary>
    public static readonly Vec4 HudAlertRed = new(0.960f, 0.240f, 0.196f, 1f);
    /// <summary>Luminous ethereal ice-blue text for Ria Silmane dream subtitles.</summary>
    public static readonly Vec4 VisionBlue = new(0.682f, 0.847f, 1f, 1f);
    /// <summary>Dark espresso ink used over hammered gold plaques and parchment scrolls.</summary>
    public static readonly Vec4 DarkInk = new(0.078f, 0.051f, 0.016f, 1f);
    /// <summary>Parchment section header crimson-brown ink color.</summary>
    public static readonly Vec4 ParchmentHeading = new(0.361f, 0.098f, 0.047f, 1f);
    /// <summary>Parchment note inset background fill.</summary>
    public static readonly Vec4 ParchmentNoteFill = new(0.588f, 0.435f, 0.247f, 1f);
    /// <summary>Parchment dark brown inner border color.</summary>
    public static readonly Vec4 ParchmentBorder = new(0.322f, 0.200f, 0.082f, 1f);
    /// <summary>Warm aged parchment button fill color.</summary>
    public static readonly Vec4 ParchmentBtnFill = new(0.667f, 0.506f, 0.298f, 1f);
    /// <summary>Warm illuminated golden-parchment hover and active button fill.</summary>
    public static readonly Vec4 ParchmentBtnActive = new(0.835f, 0.678f, 0.365f, 1f);
    /// <summary>Raised light parchment highlight bevel edge.</summary>
    public static readonly Vec4 ParchmentBevelLight = new(0.875f, 0.745f, 0.510f, 1f);
    /// <summary>Recessed dark sepia parchment shadow bevel edge.</summary>
    public static readonly Vec4 ParchmentBevelDark = new(0.380f, 0.243f, 0.106f, 1f);
    /// <summary>Deep wax-crimson ink for exit or destructive actions on parchment.</summary>
    public static readonly Vec4 ParchmentDangerInk = new(0.502f, 0.098f, 0.067f, 1f);
    /// <summary>Warm sepia footer band tint on parchment scrolls.</summary>
    public static readonly Vec4 ParchmentFooterFill = new(0.525f, 0.376f, 0.204f, 1f);
    /// <summary>Warm tan parchment keycap fill on scrolls.</summary>
    public static readonly Vec4 ParchmentKeyFill = new(0.796f, 0.651f, 0.416f, 1f);
    /// <summary>Subtle illuminated crimson inner accent line for parchment frames.</summary>
    public static readonly Vec4 OrnateCrimsonLine = new(0.490f, 0.118f, 0.094f, 1f);
    /// <summary>Warm antique filigree gold rule for ornate window frames.</summary>
    public static readonly Vec4 FiligreeGoldRule = new(0.820f, 0.608f, 0.145f, 1f);
    /// <summary>Classic OP.IMG green numeral and detail-meter fill color.</summary>
    public static readonly Vec4 ArenaGreen = new(0.275f, 0.875f, 0.298f, 1f);
    /// <summary>Flat 2D vertical Fatigue bar fill green.</summary>
    public static readonly Vec4 FatigueGreen = new(0.149f, 0.800f, 0.180f, 1f);
    /// <summary>Flat 2D vertical Health bar fill red.</summary>
    public static readonly Vec4 HealthRed = new(0.800f, 0.133f, 0.133f, 1f);
    /// <summary>Flat 2D vertical Spell Points bar fill blue.</summary>
    public static readonly Vec4 SpellBlue = new(0.133f, 0.408f, 0.839f, 1f);
    /// <summary>Magic item highlight sky blue (Character Sheet / Shops).</summary>
    public static readonly Vec4 MagicBlue = new(0.478f, 0.769f, 1f, 1f);
    /// <summary>Destructive action muted crimson text (Exit / Delete).</summary>
    public static readonly Vec4 DangerRed = new(0.910f, 0.420f, 0.345f, 1f);
    /// <summary>Solid recessed black-slate box fill (nameplate, save slots, keycaps).</summary>
    public static readonly Vec4 RecessedBlack = new(0.035f, 0.035f, 0.051f, 1f);
    /// <summary>Classic gold slot and nameplate frame border color.</summary>
    public static readonly Vec4 SlotGoldBorder = new(0.878f, 0.616f, 0.098f, 1f);
    /// <summary>Empty save slot muted bronze border color.</summary>
    public static readonly Vec4 EmptySlotBorder = new(0.349f, 0.267f, 0.114f, 1f);
    /// <summary>Granite panel raised top-left bevel highlight.</summary>
    public static readonly Vec4 GraniteLight = new(0.388f, 0.420f, 0.510f, 1f);
    /// <summary>Granite panel bottom-right bevel shadow.</summary>
    public static readonly Vec4 GraniteDark = new(0.035f, 0.039f, 0.059f, 1f);
    /// <summary>Chiseled slate button top-left bevel highlight.</summary>
    public static readonly Vec4 SlateLight = new(0.427f, 0.455f, 0.541f, 1f);
    /// <summary>Chiseled slate button bottom-right bevel shadow.</summary>
    public static readonly Vec4 SlateDark = new(0.055f, 0.063f, 0.086f, 1f);
    /// <summary>Focused 2D double-stepped gold top-left bevel highlight.</summary>
    public static readonly Vec4 FocusGoldLight = new(1f, 0.910f, 0.400f, 1f);
    /// <summary>Focused 2D double-stepped gold bottom-right bevel shadow.</summary>
    public static readonly Vec4 FocusGoldDark = new(0.745f, 0.525f, 0.055f, 1f);
    /// <summary>Hammered active gold plaque top-left bevel highlight.</summary>
    public static readonly Vec4 PlaqueLight = new(1f, 0.949f, 0.651f, 1f);
    /// <summary>Hammered active gold plaque bottom-right bevel shadow.</summary>
    public static readonly Vec4 PlaqueDark = new(0.420f, 0.271f, 0.024f, 1f);
    /// <summary>Indigo marble slab top-left bevel highlight.</summary>
    public static readonly Vec4 MarbleLight = new(0.333f, 0.314f, 0.451f, 1f);
    /// <summary>Indigo marble slab bottom-right bevel shadow.</summary>
    public static readonly Vec4 MarbleDark = new(0.047f, 0.043f, 0.075f, 1f);
    /// <summary>Teal CHARBK panel top-left bevel highlight.</summary>
    public static readonly Vec4 TealLight = new(0.235f, 0.502f, 0.561f, 1f);
    /// <summary>Teal CHARBK panel bottom-right bevel shadow.</summary>
    public static readonly Vec4 TealDark = new(0.024f, 0.078f, 0.098f, 1f);
    /// <summary>Flat 2D Xbox/Controller A button badge green.</summary>
    public static readonly Vec4 PadAGreen = new(0.149f, 0.569f, 0.208f, 1f);
    /// <summary>Flat 2D Xbox/Controller B button badge red.</summary>
    public static readonly Vec4 PadBRed = new(0.769f, 0.169f, 0.169f, 1f);
    /// <summary>Flat 2D Xbox/Controller X button badge blue.</summary>
    public static readonly Vec4 PadXBlue = new(0.137f, 0.396f, 0.741f, 1f);
    /// <summary>Flat 2D Xbox/Controller Y button badge gold.</summary>
    public static readonly Vec4 PadYGold = new(0.769f, 0.569f, 0.086f, 1f);
    /// <summary>Flat 2D Xbox/Controller shoulder/stick badge slate.</summary>
    public static readonly Vec4 PadBumper = new(0.184f, 0.200f, 0.251f, 1f);

    /// <summary>OP.IMG dark blue-charcoal mottled granite VGA color ramp.</summary>
    public static ReadOnlySpan<Vec4u8> OpGraniteRamp => OpGraniteColors;
    /// <summary>Chiseled medium-dark slate VGA color ramp for clickable buttons and idle tabs.</summary>
    public static ReadOnlySpan<Vec4u8> BtnSlateRamp => BtnSlateColors;
    /// <summary>Flat retro 2D warm-bronze mottled stone ramp for focused buttons and rows.</summary>
    public static ReadOnlySpan<Vec4u8> BtnGoldSelectedRamp => BtnGoldSelectedColors;
    /// <summary>Hammered medieval gold ramp for active tabs and shop signboards.</summary>
    public static ReadOnlySpan<Vec4u8> GoldPlaqueRamp => GoldPlaqueColors;
    /// <summary>MarbleTiles dark-indigo veined marble ramp for HUD log, shops, and NPC dialogue.</summary>
    public static ReadOnlySpan<Vec4u8> IndigoMarbleRamp => IndigoMarbleColors;
    /// <summary>CHARBK dark teal dungeon marble ramp for Character Sheet stats.</summary>
    public static ReadOnlySpan<Vec4u8> TealMarbleRamp => TealMarbleColors;
    /// <summary>Coarse neutral dark dungeon stone ramp for Character Sheet inventory.</summary>
    public static ReadOnlySpan<Vec4u8> InvDarkStoneRamp => InvDarkStoneColors;
    /// <summary>Weathered tan scroll parchment ramp for Automap, World Map, and Journal.</summary>
    public static ReadOnlySpan<Vec4u8> ParchmentRamp => ParchmentColors;

    /// <summary>Applies crisp 4x4 Bayer ordered dithering to quantize <paramref name="t"/> into <paramref name="ramp"/>.</summary>
    public static Vec4u8 SampleDithered(ReadOnlySpan<Vec4u8> ramp, float t, int x, int y, float ditherAmount)
    {
        var bayer = ((y & 3) * 4 + (x & 3)) switch
        {
            0 => 0, 1 => 8, 2 => 2, 3 => 10,
            4 => 12, 5 => 4, 6 => 14, 7 => 6,
            8 => 3, 9 => 11, 10 => 1, 11 => 9,
            12 => 15, 13 => 7, 14 => 13, _ => 5,
        };
        var adjusted = Math.Clamp(t + (bayer / 16f - 0.5f) * ditherAmount, 0f, 0.9999f);
        return ramp[(int)(adjusted * ramp.Length)];
    }
}
