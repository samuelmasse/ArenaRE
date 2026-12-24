namespace ArenaRE;

/// <summary>Drives the Mages Guild standard spell inspection screen (<c>BUYSPELL.IMG</c>) and purchase handoff.</summary>
[Level]
public class LevelShopSpellPreviewController(
    AppMenuHost menuHost,
    WorldSession session,
    WorldShopPricing pricing,
    WorldSpellmaker spellmaker,
    WorldShopTextContexts textContexts,
    LevelShopRuntime runtime,
    LevelShopSpellmakerTransitions spellmakerTransitions,
    LevelShopHaggleController haggleController)
{
    /// <summary>Builds preview metadata for a guild spell option and transitions into <c>BUYSPELL.IMG</c>.</summary>
    public void OpenSpellPreview(int spellOptionIndex)
    {
        var guildSpells = runtime.Data.Stock.GuildSpells;

        if ((uint)spellOptionIndex >= (uint)guildSpells.Count)
            return;

        ref var box = ref runtime.Submodals.MessageBox;
        box.PreviewSpellOptionIndex = spellOptionIndex;
        box.PreviewSpellView = BuildPreviewView(guildSpells[spellOptionIndex]);
        session.State.Carryover.Render.SpellPreviewPinnedBlock = true;
        spellmakerTransitions.StartSpellPreviewEnter(() => runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.SpellPreview);
    }

    /// <summary>Polls Back, Exit, and Buy inputs on the active <c>BUYSPELL.IMG</c> preview screen.</summary>
    public void UpdateSpellPreviewOverlay()
    {
        var controls = menuHost.Controls;
        var keyboard = menuHost.Keyboard;
        var mouse = menuHost.Mouse;
        var canClick = menuHost.CanAcceptRawClick;
        var cursorPos = runtime.Data.Nav.CursorPos;
        var clicked = canClick && mouse.IsMainPressed();

        if (controls.MenuCancel.WasPressed
            || (canClick && mouse.IsSecondaryPressed())
            || (clicked && AppMenuHost.ContainsInclusive(ShopServiceLayout.PreviewBackRect, cursorPos)))
        {
            spellmakerTransitions.StartSpellPreviewExit(() =>
            {
                ref var nav = ref runtime.Data.Nav;
                nav.ActiveOverlay = ShopOverlayKind.List;
                nav.ActiveListPurpose = ShopListPurpose.GuildBuySpells;
            });
            return;
        }

        if (clicked && AppMenuHost.ContainsInclusive(ShopServiceLayout.PreviewExitRect, cursorPos))
        {
            spellmakerTransitions.StartSpellPreviewExit(() =>
            {
                ref var nav = ref runtime.Data.Nav;
                nav.ActiveMenuPage = ShopMenuPage.Root;
                nav.ActiveOverlay = ShopOverlayKind.None;
            });
            return;
        }

        if (keyboard.IsKeyPressed(Keys.B)
            || controls.MenuConfirm.WasPressed
            || (clicked && AppMenuHost.ContainsInclusive(ShopServiceLayout.PreviewBuyRect, cursorPos)))
        {
            BeginPurchasePreviewedSpell();
        }
    }

    /// <summary>Returns from the guild spell preview screen to the buy-spells list for Modern UI.</summary>
    public void ModernBackToList()
    {
        spellmakerTransitions.RestoreWorldPalette();
        ref var nav = ref runtime.Data.Nav;
        nav.ActiveOverlay = ShopOverlayKind.List;
        nav.ActiveListPurpose = ShopListPurpose.GuildBuySpells;
    }

    /// <summary>Initiates purchase of the currently previewed guild spell for Modern UI.</summary>
    public void ModernBuyPreviewedSpell() => BeginPurchasePreviewedSpell();

    private ShopSpellPreviewView BuildPreviewView(GuildSpellOption opt)
    {
        var previewDraft = new SpellmakerDraft();
        previewDraft.LoadFromSpellDefinition(opt.Spell);
        spellmaker.Forms.PopulateDraftMetadata(previewDraft);

        var descLines = new List<string>();

        for (var s = 0; s < SpellmakerDraft.MaxEffectSlots; s++)
        {
            if (previewDraft.GetEffectId(s) == SpellmakerDraft.EmptySlot)
                continue;

            var effTitle = spellmaker.Formatter.FormatEffectName(previewDraft, s);

            if (!string.IsNullOrEmpty(effTitle))
                descLines.Add(effTitle);

            var formatted = spellmaker.Formatter.FormatEffectDescription(previewDraft, s);

            if (formatted.Count > 0)
                descLines.AddRange(formatted);
        }

        var elemName = !spellmaker.Forms.UpdateElementRequirement(previewDraft)
            ? ResolveElementName(spellmaker.Forms.GetElementOptions(previewDraft), previewDraft.Element)
            : "None";
        var tgtName = ResolveTargetName(spellmaker.Forms.GetTargetOptions(previewDraft), previewDraft.TargetType);
        var previewCost = pricing.ApplyHolidayPrice(opt.Spell.Cost, ShopRules.BuildingKindMagesGuild, 2);
        var spCost = (ushort)Math.Max(1, previewCost / Math.Max(1, session.Player.Identity.Level + 1));
        return new(opt.Spell.Name, elemName, tgtName, spCost, opt.Price, descLines, opt.AlreadyKnown);
    }

    private void BeginPurchasePreviewedSpell()
    {
        var guildSpells = runtime.Data.Stock.GuildSpells;
        var optIndex = runtime.Submodals.MessageBox.PreviewSpellOptionIndex;

        if ((uint)optIndex >= (uint)guildSpells.Count)
            return;

        var opt = guildSpells[optIndex];

        if (opt.AlreadyKnown)
        {
            spellmakerTransitions.StartSpellPreviewExit(() =>
            {
                runtime.Data.Nav.StatusMessage = $"You already know {opt.Spell.Name}.";
                runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.List;
            });
            return;
        }

        spellmakerTransitions.StartSpellPreviewExit(() =>
        {
            ref readonly var id = ref runtime.Data.BuildingIdentity;
            ref readonly var profile = ref runtime.Data.BuildingProfile;
            var ctx = textContexts.BuildShopContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, opt.Spell.Name);
            var personality = session.Player.Attributes.Attrs256[(int)PlayerAttribute.Personality];
            runtime.Data.BuildingProfile.ShopProfile = profile.ShopProfile with
            {
                ShopQuality = HaggleRules.GuildBug11Quality,
                PriceFactor = HaggleRules.GuildBug11Mood,
            };
            haggleController.BeginHaggle(
                ShopHagglePurpose.GuildBuySpell,
                optIndex,
                1,
                new(
                    HaggleMode.BuyGuild,
                    opt.Price,
                    new(HaggleRules.GuildBug11Quality, HaggleRules.GuildBug11Mood, personality, 0, WorldGeography.BuildingKindMagesGuild),
                    new(profile.MerchantName, opt.Spell.Name, 2, null, 0, ctx),
                    false,
                    false),
                $"Buy Spell: {opt.Spell.Name}");
        });
    }

    private static string ResolveElementName(
        IReadOnlyList<(SpellmakerElement Element, string Name)> opts,
        SpellmakerElement element)
    {
        for (var i = 0; i < opts.Count; i++)
        {
            if (opts[i].Element == element)
                return opts[i].Name;
        }

        return element.ToString();
    }

    private static string ResolveTargetName(
        IReadOnlyList<(SpellmakerTargetType TargetType, string Name)> opts,
        SpellmakerTargetType target)
    {
        for (var i = 0; i < opts.Count; i++)
        {
            if (opts[i].TargetType == target)
                return opts[i].Name;
        }

        return target.ToString();
    }
}
