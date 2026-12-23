namespace ArenaRE;

/// <summary>Hitboxes, colors, and list geometry constants for the classic 2-page Character Sheet.</summary>
public static class CharSheetLayout
{
    /// <summary>Visible inventory or spell list row count on Page 2.</summary>
    public const int VisibleListRows = 7;

    /// <summary>Maximum character name length for inline Page 1 editing.</summary>
    public const int MaxCharacterNameChars = 20;

    /// <summary>Bonus attribute points granted when consuming the Oghma Infinium.</summary>
    public const int OghmaInfiniumBonusPoints = 50;

    /// <summary>Background fill color behind inline character name editing.</summary>
    public const byte NameEditBgColor = 0xFB;

    /// <summary>Bright text color on character sheet panels.</summary>
    public const byte SheetTextBright = 0xFE;

    /// <summary>Description highlight color on Page 2 panel and equipped items.</summary>
    public const byte SheetTextDesc = 0x55;

    /// <summary>Alert / unusable / quest-line color on Page 2.</summary>
    public const byte SheetTextAlert = 0xA0;

    /// <summary>Usable unequipped inventory item row color.</summary>
    public const byte ItemUsableColor = 0x58;

    /// <summary>Equipped usable inventory item row color.</summary>
    public const byte ItemEquippedColor = 0x55;

    /// <summary>Unidentified enchanted unequipped item row color.</summary>
    public const byte ItemEnchantedColor = 0x68;

    /// <summary>Unidentified enchanted equipped item row color.</summary>
    public const byte ItemEnchantedEquippedColor = 0x65;

    /// <summary>Spellbook row text color.</summary>
    public const byte SpellListColor = 0x53;

    /// <summary>Page 2 message-box text color inherited from paperdoll AC drawing.</summary>
    public const byte Page2ModalColor = 0xC3;

    /// <summary>Ink text color on the <c>CHARSPEL.IMG</c> spellbook parchment.</summary>
    public const byte SpellPageTextColor = 0xA0;

    /// <summary>Confirmation prompt text color on <c>CHARSPEL.IMG</c>.</summary>
    public const byte SpellPageConfirmTextColor = 0xFE;

    /// <summary>Confirmation option highlight color on <c>CHARSPEL.IMG</c>.</summary>
    public const byte SpellPageConfirmHighlightColor = 0xFE;

    /// <summary>Maximum character count for inline spellbook spell renaming.</summary>
    public const int SpellPageMaxNameChars = 32;

    /// <summary>Classic VGA retrace hold applied when scrolling the Page 2 list with arrow buttons.</summary>
    public const int EquipScrollHoldRetraces = 10;

    /// <summary>Minimum Y coordinate of the <c>CHARSPEL.IMG</c> bottom action bar.</summary>
    public const int SpellPageBarMinY = 184;

    /// <summary>Maximum X coordinate of the Next Spell button on <c>CHARSPEL.IMG</c>.</summary>
    public const int SpellPageNextMaxX = 60;

    /// <summary>Minimum X coordinate of the Previous Spell button on <c>CHARSPEL.IMG</c>.</summary>
    public const int SpellPagePrevMinX = 98;

    /// <summary>Maximum X coordinate of the Previous Spell button on <c>CHARSPEL.IMG</c>.</summary>
    public const int SpellPagePrevMaxX = 165;

    /// <summary>Minimum X coordinate of the Delete Spell button on <c>CHARSPEL.IMG</c>.</summary>
    public const int SpellPageDeleteMinX = 206;

    /// <summary>Maximum X coordinate of the Delete Spell button on <c>CHARSPEL.IMG</c>.</summary>
    public const int SpellPageDeleteMaxX = 259;

    /// <summary>Minimum X coordinate of the Exit button on <c>CHARSPEL.IMG</c>.</summary>
    public const int SpellPageExitMinX = 280;

    /// <summary>Page 1 clickable character name edit rectangle.</summary>
    public static readonly Box2i NameEditRect = new(new(11, 7), new(161, 16));

    /// <summary>Page 1 Next Page button hitbox.</summary>
    public static readonly Box2i P1NextPageRect = new(new(106, 178), new(158, 193));

    /// <summary>Page 1 Done button hitbox.</summary>
    public static readonly Box2i P1DoneRect = new(new(12, 176), new(40, 193));

    /// <summary>Page 2 scrollable 7-row equipment/spell list hitbox.</summary>
    public static readonly Box2i P2ListRect = new(new(14, 50), new(156, 127));

    /// <summary>Page 2 list scroll-down arrow hitbox (left arrow on <c>EQUIP.IMG</c>).</summary>
    public static readonly Box2i P2DownRect = new(new(12, 128), new(20, 136));

    /// <summary>Page 2 list scroll-up arrow hitbox (right arrow on <c>EQUIP.IMG</c>).</summary>
    public static readonly Box2i P2UpRect = new(new(149, 128), new(157, 136));

    /// <summary>Clickable spell name inline edit hitbox on <c>CHARSPEL.IMG</c>.</summary>
    public static readonly Box2i SpellPageNameEditRect = new(new(69, 48), new(131, 57));

    /// <summary>Page 2 Use Item action button hitbox.</summary>
    public static readonly Box2i P2UseRect = new(new(26, 128), new(78, 137));

    /// <summary>Page 2 Quest/Staff Progress action button hitbox.</summary>
    public static readonly Box2i P2QuestsRect = new(new(84, 128), new(144, 137));

    /// <summary>Page 2 Drop button hitbox.</summary>
    public static readonly Box2i P2DropRect = new(new(124, 188), new(172, 200));

    /// <summary>Page 2 Done (return to Page 1) button hitbox.</summary>
    public static readonly Box2i P2DoneRect = new(new(0, 188), new(47, 200));

    /// <summary>Page 2 Spells/Equipment toggle button hitbox.</summary>
    public static readonly Box2i P2SpellbookRect = new(new(47, 188), new(124, 200));

    /// <summary>Returns the attribute selection row hitbox for attribute <paramref name="index"/> (0..7).</summary>
    public static Box2i GetAttrSelectRect(int index) => new(new(7, 52 + index * 8), new(37, 60 + index * 8));

    /// <summary>Returns the increment (+) arrow hitbox for <paramref name="selectedAttr"/>.</summary>
    public static Box2i GetUpArrowRect(int selectedAttr) => new(new(38, 48 + selectedAttr * 8), new(50, 56 + selectedAttr * 8));

    /// <summary>Returns the decrement (-) arrow hitbox for <paramref name="selectedAttr"/>.</summary>
    public static Box2i GetDownArrowRect(int selectedAttr) => new(new(38, 57 + selectedAttr * 8), new(50, 66 + selectedAttr * 8));
}
