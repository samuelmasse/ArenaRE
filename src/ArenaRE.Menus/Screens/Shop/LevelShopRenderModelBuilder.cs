namespace ArenaRE;

/// <summary>Assembles immutable <see cref="ShopRenderModel"/> snapshots from live shop runtime state.</summary>
[Level]
public class LevelShopRenderModelBuilder(
    AppArenaContent content,
    WorldHaggle haggle,
    WorldSpellmaker spellmaker,
    LevelShopRuntime runtime,
    LevelShopMenuListBuilder menuListBuilder)
{
    /// <summary>Builds the complete frame view-model for <see cref="LevelShopServiceRenderer"/>.</summary>
    public ShopRenderModel BuildRenderModel()
    {
        ref readonly var identity = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        ref readonly var nav = ref runtime.Data.Nav;
        ref readonly var box = ref runtime.Submodals.MessageBox;
        var (menuTitle, menuOptions) = menuListBuilder.BuildCurrentMenu();
        var listView = BuildListView(in nav);
        var haggleView = BuildHaggleView(in nav, profile.MerchantName);
        var numView = BuildNumericView(in nav);
        var yesNoView = BuildYesNoView(in nav);
        ShopSpellPreviewView? previewView = nav.ActiveOverlay == ShopOverlayKind.SpellPreview ? box.PreviewSpellView : null;
        var smView = BuildSpellmakerView(in nav);
        var showGoldLeft = ShouldShowGoldLeft(in nav);
        var hideCursor = ShouldHideCursor(in nav);

        var chrome = new ShopChromeView(
            identity.ShopKind,
            profile.BuildingTitle,
            menuTitle,
            menuOptions,
            nav.StatusMessage,
            showGoldLeft,
            hideCursor);
        ShopMessageBoxView? msgBox = nav.ActiveOverlay is ShopOverlayKind.MessageBox or ShopOverlayKind.StripMessage
            ? new(box.Text, box.Color, box.StripTextX > 0 ? box.StripTextX : LevelShopModalRenderer.DefaultStripTextX, box.UseFontA)
            : null;
        var payloads = new ShopOverlayPayloadView(
            listView,
            haggleView,
            numView,
            yesNoView,
            previewView,
            smView,
            msgBox,
            runtime.Flags.LingeringHaggleButtonsImg);
        return new(chrome, nav.ActiveOverlay, payloads, nav.CursorPos, nav.StackedMenuOpenCursor);
    }

    private ShopListView BuildListView(in ShopNavigationState nav)
    {
        if (nav.ActiveOverlay != ShopOverlayKind.List)
            return new(null, ArenaListKind.NewPopList, null, nav.ListScroll, nav.ListSelected);

        var (title, kind, items) = menuListBuilder.BuildActiveListData();
        return new(title, kind, items, nav.ListScroll, nav.ListSelected);
    }

    private ShopHaggleView? BuildHaggleView(in ShopNavigationState nav, string merchantName)
    {
        if (nav.ActiveOverlay != ShopOverlayKind.Haggle)
            return null;

        ref readonly var modal = ref runtime.Data.HaggleModal;
        ref readonly var flow = ref runtime.Data.HaggleFlow;
        var haggleStatus = haggle.Status;
        var header = new ShopHaggleHeaderView(
            modal.Title,
            merchantName,
            haggleStatus.Mode,
            haggleStatus.DisplayPrice,
            haggleStatus.RepairDays,
            haggleStatus.RoundsLeft);
        var promptLabel = haggleStatus.Mode == HaggleMode.Repair
            ? (flow.RepairDaysMode ? "Desired Days:" : "Gold Offer:")
            : haggle.OfferPromptText;
        return new(
            header,
            flow.CanCounterOffer,
            modal.Dialogue,
            runtime.Data.InputBuffer.ToString(),
            promptLabel,
            flow.RepairDaysMode,
            flow.Phase);
    }

    private ShopNumericInputView? BuildNumericView(in ShopNavigationState nav)
    {
        if (nav.ActiveOverlay != ShopOverlayKind.NumericInput)
            return null;

        ref readonly var num = ref runtime.Submodals.Numeric;
        return new(num.Title, num.Prompt, runtime.Data.InputBuffer.ToString(), num.Hint, num.IsDosMenuScrnPrompt);
    }

    private ShopYesNoView? BuildYesNoView(in ShopNavigationState nav)
    {
        if (nav.ActiveOverlay != ShopOverlayKind.YesNo)
            return null;

        ref readonly var yn = ref runtime.Submodals.YesNo;
        var isRepairStrip = yn.Purpose is ShopYesNoPurpose.RepairNewOrOld or ShopYesNoPurpose.ConfirmRepairQuote;
        var isMenuScrnStrip = yn.Purpose is ShopYesNoPurpose.ConfirmTempleHeal
            or ShopYesNoPurpose.ConfirmGuildIdentify
            or ShopYesNoPurpose.ConfirmTavernSneak || isRepairStrip;
        var stripImage = isMenuScrnStrip ? (yn.Purpose == ShopYesNoPurpose.RepairNewOrOld ? "NEWOLD.IMG" : "YESNO.IMG") : null;
        var body = yn.Purpose == ShopYesNoPurpose.ConfirmGuildIdentify
            ? TextFormattingRules.CollapseTextSpaces(TextFormattingRules.ReplaceNewlinesWithSpaces(yn.Body))
            : isMenuScrnStrip
                ? TextFormattingRules.CollapseTextSpaces(HaggleRules.CleanAndWrapText(yn.Body, HaggleRules.DefaultWrapWidth))
                : yn.Body;
        return new(
            yn.Purpose,
            yn.Title,
            body,
            yn.YesLabel,
            yn.NoLabel,
            yn.ThirdLabel,
            stripImage,
            nav.StackedMenuOpenCursor);
    }

    private ShopSpellmakerView? BuildSpellmakerView(in ShopNavigationState nav)
    {
        if (nav.ActiveOverlay != ShopOverlayKind.Spellmaker)
            return null;

        ref readonly var sm = ref runtime.Submodals.SpellmakerEditor;
        var lists = runtime.Submodals.SpellmakerLists;
        var cc = content.Catalog.Tables.Domains.UiScreens.CharCreation;
        var subMenuTitle = sm.SubOverlay switch
        {
            SpellmakerSubOverlayKind.EffectsActionMenu =>
                content.Catalog.Tables.Domains.WorldDomain.Spellmaker.Strings.EffectsMenu.Title,
            SpellmakerSubOverlayKind.ClearConfirmMenu => cc.GenderAndConfirm.ConfirmTitle,
            _ => null,
        };
        IReadOnlyList<string>? subMenuOptions = sm.SubOverlay switch
        {
            SpellmakerSubOverlayKind.EffectsActionMenu =>
                LevelShopMenuListBuilder.BuildSpellmakerEffectsMenuOptions(content, spellmaker),
            SpellmakerSubOverlayKind.ClearConfirmMenu => cc.Menus.Confirm.Options,
            _ => null,
        };
        var picker = new ShopSpellmakerPickerView(
            subMenuTitle,
            subMenuOptions,
            sm.SubOverlay == SpellmakerSubOverlayKind.PickerList ? GetSpellmakerPickerTitle(sm.PickerPurpose) : null,
            sm.SubOverlay == SpellmakerSubOverlayKind.PickerList ? lists.PickerLabels : null,
            lists.ListScroll,
            lists.ListSelected);
        var activeForm = sm.SubOverlay == SpellmakerSubOverlayKind.EffectForm
            ? BuildSpellmakerFormView(sm.FormSlotIndex, sm.FormSelectedControl)
            : (ShopSpellmakerFormView?)null;
        return new(
            spellmaker,
            runtime.Data.InputBuffer.ToString(),
            sm.NameDrawnAtEditY,
            sm.EditingName && sm.NameCursorVisible,
            sm.ClearConfirmTextColor == 0 ? (byte)0xA0 : sm.ClearConfirmTextColor,
            sm.SubOverlay,
            picker,
            activeForm,
            sm.SubOverlay == SpellmakerSubOverlayKind.MessageBox ? lists.MessageBoxText : null,
            lists.StatusLine);
    }

    private ShopSpellmakerFormView BuildSpellmakerFormView(int slotIndex, int selectedControl)
    {
        var form = spellmaker.GetSlotFormDescriptor(slotIndex);
        var costRelPos = default(Vec2i);
        var doneRelRect = default(Box2i);

        if (content.IsLoaded && form.FormNumber is >= 1 and <= 17)
        {
            var tpl = content.Catalog.Tables.Domains.WorldDomain.Spellmaker.Forms[form.FormNumber - 1];
            costRelPos = new(tpl.CostRelativePos.X, tpl.CostRelativePos.Y);
            doneRelRect = tpl.DoneButtonRect;
        }

        var dispCost = spellmaker.ComputeDisplayedSlotCost(slotIndex);
        var title = spellmaker.FormatEffectName(slotIndex);
        var clampedSel = Math.Clamp(selectedControl, 0, Math.Max(0, form.Controls.Count - 1));
        return new(slotIndex, title, form, dispCost, clampedSel, costRelPos, doneRelRect);
    }

    private static bool ShouldShowGoldLeft(in ShopNavigationState nav) =>
        (nav.ActiveOverlay == ShopOverlayKind.None && nav.ActiveMenuPage is ShopMenuPage.StoreBuy or ShopMenuPage.GuildBuy)
        || (nav.ActiveOverlay == ShopOverlayKind.List
            && nav.ActiveListPurpose is ShopListPurpose.StoreBuyWeapons or ShopListPurpose.StoreBuyArmor
                or ShopListPurpose.StoreSellInventory or ShopListPurpose.StoreRepairInventory
                or ShopListPurpose.StoreRepairReasons or ShopListPurpose.GuildBuyPotions
                or ShopListPurpose.GuildBuySpells or ShopListPurpose.GuildBuyMagicItems
                or ShopListPurpose.TavernBuyDrink or ShopListPurpose.TavernRentRoom);

    private bool ShouldHideCursor(in ShopNavigationState nav) =>
        nav.ActiveOverlay == ShopOverlayKind.MessageBox
        || (nav.ActiveOverlay == ShopOverlayKind.Spellmaker
            && (runtime.Submodals.SpellmakerEditor.SubOverlay == SpellmakerSubOverlayKind.MessageBox
                || runtime.Submodals.SpellmakerEditor.EditingName
                || runtime.Submodals.SpellmakerLists.NameEditExitHideCursor))
        || (nav.ActiveOverlay == ShopOverlayKind.NumericInput && runtime.Submodals.Numeric.IsDosMenuScrnPrompt)
        || (nav.ActiveOverlay == ShopOverlayKind.Haggle
            && HaggleRules.IsStandardDosHaggleMode(haggle.Status.Mode)
            && runtime.Data.HaggleFlow.Phase == ShopHagglePhase.EnterOffer);

    private static string GetSpellmakerPickerTitle(SpellmakerPickerPurpose purpose) => purpose switch
    {
        SpellmakerPickerPurpose.Effect => "SELECT EFFECT",
        SpellmakerPickerPurpose.Kind => "SELECT KIND",
        SpellmakerPickerPurpose.SubKind => "SELECT SUBTYPE",
        SpellmakerPickerPurpose.ModifySlot => "MODIFY EFFECT",
        SpellmakerPickerPurpose.DeleteSlot => "DELETE EFFECT",
        SpellmakerPickerPurpose.Target => "SELECT TARGET",
        SpellmakerPickerPurpose.Element => "SELECT ELEMENT",
        _ => "SPELLMAKER",
    };
}
