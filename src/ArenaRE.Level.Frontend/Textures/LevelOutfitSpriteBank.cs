namespace ArenaRE;

/// <summary>Builds layered humanoid combat outfit sprite plans and resolves composited weapon/shield draw layers.</summary>
[Level]
public class LevelOutfitSpriteBank(AppArenaContent content, LevelSpriteLoader sprites)
{
    private readonly Dictionary<int, LevelOutfitSpritePlan> guardPlans = [];
    private readonly Dictionary<int, LevelOutfitSpritePlan> npcClassPlans = [];

    /// <summary>Computes the drawn weapon list index, weapon class (0..9), and drawn-weapon flag.</summary>
    public ushort ComputeOutfitWeapon(
        OutfitLook look, ReadOnlySpan<InventoryItem> inventory, out byte weaponClass, out bool hasDrawnWeapon)
    {
        weaponClass = LevelOutfitRules.ComputeWeaponClass(inventory, true);

        if (weaponClass >= LevelTextureBank.WeaponClassBareHandsBase)
        {
            hasDrawnWeapon = false;
            return weaponClass;
        }

        hasDrawnWeapon = true;
        var mappedClass = LevelOutfitRules.RemapDrawnWeaponClass(weaponClass);
        var drawnClasses = content.Catalog.Tables.Domains.Media.Textures.Weapons.DrawnWeaponClasses;

        for (var index = 0; index < drawnClasses.Length; index++)
        {
            if (mappedClass != drawnClasses[index])
                continue;

            if (look == OutfitLook.Plate)
                return (ushort)(index + 3);

            if (look == OutfitLook.Barbarian)
                return (ushort)(index + 6);

            if (look > OutfitLook.Unarmored)
                hasDrawnWeapon = false;

            return (ushort)index;
        }

        hasDrawnWeapon = false;
        return mappedClass;
    }

    /// <summary>Replaces characters [2..4] of <paramref name="template"/> with the 3-letter look tag and gender prefix.</summary>
    public string FormatOutfitBody(string template, OutfitLook look, bool isFemale)
    {
        if (template.Length < 5)
            return template;

        var lookTags = content.Catalog.Tables.Domains.Media.Textures.Outfits.LookTags;
        var lookIdx = (int)look;
        var tag = (uint)lookIdx < (uint)lookTags.Length ? lookTags[lookIdx] : string.Empty;
        var chars = template.ToCharArray();

        if (tag.Length >= 3)
        {
            chars[2] = tag[0];
            chars[3] = tag[1];
            chars[4] = tag[2];
        }

        if (look != OutfitLook.Plate && isFemale)
            chars[0] = '1';

        return new string(chars);
    }

    /// <summary>Selects and formats the attack sprite template for <paramref name="look"/> and <paramref name="weaponClass"/>.</summary>
    public string FormatOutfitAttack(OutfitLook look, byte weaponClass, bool isFemale)
    {
        var outfits = content.Catalog.Tables.Domains.Media.Textures.Outfits;
        var template = outfits.Attack;

        if (look == OutfitLook.Monk)
            template = outfits.MonkKick;
        else if (look == OutfitLook.Mage && weaponClass == LevelTextureBank.WeaponClassSword && outfits.MageAttack.Length > 0)
            template = outfits.MageAttack[0];
        else if (look == OutfitLook.Mage && weaponClass == LevelTextureBank.WeaponClassStaff && outfits.MageAttack.Length > 1)
            template = outfits.MageAttack[1];
        else if (weaponClass == LevelTextureBank.WeaponClassBow)
            template = outfits.Bow;

        return FormatOutfitBody(template, look, isFemale);
    }

    /// <summary>Selects an outfit weapon or shield overlay template and applies gender prefix.</summary>
    public string? FormatOutfitAdd(bool isShieldList, int index, OutfitLook look, bool isFemale)
    {
        var weapons = content.Catalog.Tables.Domains.Media.Textures.Weapons;
        var list = isShieldList ? weapons.OutfitShieldTemplates : weapons.OutfitWeaponTemplates;

        if ((uint)index >= (uint)list.Length)
            return null;

        var entry = list[index];

        if (string.IsNullOrEmpty(entry))
            return null;

        return look != OutfitLook.Plate && isFemale ? string.Concat("1", entry.AsSpan(1)) : entry;
    }

    /// <summary>Builds the complete layered humanoid combat sprite plan for an NPC or city guard.</summary>
    public LevelOutfitSpritePlan BuildPersonOutfit(
        string actorName, byte actorClassByte, bool isFemale, ReadOnlySpan<InventoryItem> inventory)
    {
        if (string.IsNullOrEmpty(actorName))
        {
            var emptyTemplates = new LevelOutfitSpriteTemplates(string.Empty, string.Empty, null, null, []);
            return new(
                OutfitLook.Unarmored, OutfitShieldVariant.None, LevelOutfitRules.OutfitNoWeapon,
                LevelTextureBank.WeaponClassBareHandsBase + 2, false, false, emptyTemplates);
        }

        var look = LevelOutfitRules.ComputeOutfitLook(actorClassByte, inventory, out _);
        var shield = LevelOutfitRules.ComputeOutfitShield(look, inventory, out var hasDrawnShield);
        var weaponIndex = ComputeOutfitWeapon(look, inventory, out var weaponClass, out var hasDrawnWeapon);
        var walkTemplate = FormatOutfitBody(content.Catalog.Tables.Domains.Media.Textures.Outfits.Walk, look, isFemale);
        var attackTemplate = FormatOutfitAttack(look, weaponClass, isFemale);
        var list = new List<string>(4);

        if (!string.IsNullOrEmpty(walkTemplate))
            list.Add(walkTemplate);

        if (!string.IsNullOrEmpty(attackTemplate))
            list.Add(attackTemplate);

        var weaponTemplate = weaponIndex != LevelOutfitRules.OutfitNoWeapon
            ? FormatOutfitAdd(false, weaponIndex, look, isFemale)
            : null;

        if (!string.IsNullOrEmpty(weaponTemplate))
            list.Add(weaponTemplate);

        var shieldTemplate = shield != OutfitShieldVariant.None
            ? FormatOutfitAdd(true, (int)shield - 1, look, isFemale)
            : null;

        if (!string.IsNullOrEmpty(shieldTemplate))
            list.Add(shieldTemplate);

        var templates = new LevelOutfitSpriteTemplates(walkTemplate, attackTemplate, weaponTemplate, shieldTemplate, list);
        return new(look, shield, weaponIndex, weaponClass, hasDrawnWeapon, hasDrawnShield, templates);
    }

    /// <summary>Builds the canonical city guard outfit plan for rank (0..2).</summary>
    public LevelOutfitSpritePlan BuildGuardOutfitPlan(int guardRank, bool isFemale)
    {
        var rank = Math.Clamp(guardRank, 0, 2);
        var inv = new InventoryItem[8];
        var slot = 0;

        if (content.IsLoaded)
        {
            var armorSlots = content.Catalog.Tables.Combat.GuardArmor;

            for (var i = 0; i < armorSlots.Length && slot < inv.Length; i++)
                inv[slot++] = ItemFactory.CreatePlainArmor(armorSlots[i], InventoryItem.ArmorKindPlate, true);

            var shields = content.Catalog.Tables.Combat.GuardShields;

            if ((uint)rank < (uint)shields.Length && slot < inv.Length)
                inv[slot++] = ItemFactory.CreatePlainArmor(shields[rank], InventoryItem.ArmorKindPlate, true);
        }

        if (slot < inv.Length)
            inv[slot] = ItemFactory.CreatePlainWeapon(5, true);

        return BuildPersonOutfit("Guard", LevelOutfitRules.ClassGuardByte, isFemale, inv);
    }

    /// <summary>Builds an outfit plan for a humanoid NPC class using rolled equipment.</summary>
    public LevelOutfitSpritePlan BuildHumanoidOutfitPlan(
        int npcClassIndex, bool isFemale, byte weaponType, byte armorQuality, byte shieldType)
    {
        var clsIdx = Math.Clamp(npcClassIndex, 0, 17);
        var classes = content.Catalog.Characters.Classes;
        var cls = content.IsLoaded && (uint)clsIdx < (uint)classes.Count ? classes[clsIdx] : default;
        var inv = new InventoryItem[8];
        var slot = 0;

        if (cls.MinArmorKind <= 2 && content.IsLoaded)
        {
            var armorKind = (byte)Math.Clamp((int)armorQuality, 0, 2);
            var basePieces = content.Catalog.Tables.Encounters.NpcBaseArmorPieces;

            for (var i = 0; i < basePieces.Length && slot < inv.Length; i++)
                inv[slot++] = ItemFactory.CreatePlainArmor(basePieces[i], armorKind, true);
        }

        if (weaponType != 0xFF && slot < inv.Length)
            inv[slot++] = ItemFactory.CreatePlainWeapon(weaponType, true);

        if (shieldType != 0xFF && slot < inv.Length)
            inv[slot] = ItemFactory.CreatePlainArmor(shieldType, (byte)Math.Clamp((int)armorQuality, 0, 2), true);

        return BuildPersonOutfit(string.IsNullOrEmpty(cls.Name) ? "NPC" : cls.Name, cls.ClassId, isFemale, inv);
    }

    /// <summary>Builds a default outfit plan for one of the 18 humanoid NPC classes (0..17).</summary>
    public LevelOutfitSpritePlan BuildNpcClassOutfitPlan(int npcClassIndex, bool isFemale)
    {
        var clsIdx = Math.Clamp(npcClassIndex, 0, 17);
        var classes = content.Catalog.Characters.Classes;
        var cls = content.IsLoaded && (uint)clsIdx < (uint)classes.Count ? classes[clsIdx] : default;
        var inv = new InventoryItem[8];
        var slot = 0;

        if (cls.MinArmorKind <= 2 && content.IsLoaded)
        {
            var basePieces = content.Catalog.Tables.Encounters.NpcBaseArmorPieces;

            for (var i = 0; i < basePieces.Length && slot < inv.Length; i++)
                inv[slot++] = ItemFactory.CreatePlainArmor(basePieces[i], cls.MinArmorKind, true);
        }

        byte weaponType = cls.AllowedWeapons != null && cls.AllowedWeapons.Count > 0 ? cls.AllowedWeapons[0] : (byte)0;

        if (slot < inv.Length)
            inv[slot++] = ItemFactory.CreatePlainWeapon(weaponType, true);

        if (cls.AllowedShields != null && cls.AllowedShields.Count > 0 && slot < inv.Length)
            inv[slot] = ItemFactory.CreatePlainArmor(cls.AllowedShields[0], InventoryItem.ArmorKindPlate, true);

        return BuildPersonOutfit(string.IsNullOrEmpty(cls.Name) ? "NPC" : cls.Name, cls.ClassId, isFemale, inv);
    }

    /// <summary>Resolves all composited draw layers for a humanoid <paramref name="plan"/>.</summary>
    public bool ResolveOutfitLayers(
        LevelOutfitSpritePlan plan,
        int relativeOctant,
        bool isAttacking,
        int animFrame,
        List<LevelOutfitLayerDraw> outLayers,
        bool includeShieldLayer,
        bool includeWeaponLayer)
    {
        outLayers.Clear();

        if (!content.IsLoaded || string.IsNullOrEmpty(plan.WalkTemplate))
            return false;

        if (!isAttacking)
            return TryAddWalkLayer(plan, relativeOctant, animFrame, outLayers);

        return TryAddAttackLayers(plan, animFrame, outLayers, includeShieldLayer, includeWeaponLayer);
    }

    /// <summary>Returns a cached city guard outfit plan for rank (0..2).</summary>
    public LevelOutfitSpritePlan GetOrBuildGuardPlan(int guardRank)
    {
        var rank = Math.Clamp(guardRank, 0, 2);

        if (!guardPlans.TryGetValue(rank, out var plan))
        {
            plan = BuildGuardOutfitPlan(rank, false);
            guardPlans[rank] = plan;
        }

        return plan;
    }

    /// <summary>Returns a cached NPC class outfit plan for class index (0..17).</summary>
    public LevelOutfitSpritePlan GetOrBuildNpcClassPlan(int npcClassIndex)
    {
        var key = Math.Clamp(npcClassIndex, 0, 17);

        if (!npcClassPlans.TryGetValue(key, out var plan))
        {
            plan = BuildNpcClassOutfitPlan(key, false);
            npcClassPlans[key] = plan;
        }

        return plan;
    }

    /// <summary>Clears cached guard and NPC class outfit plans.</summary>
    public void Clear()
    {
        guardPlans.Clear();
        npcClassPlans.Clear();
    }

    private bool TryAddWalkLayer(
        LevelOutfitSpritePlan plan, int relativeOctant, int animFrame, List<LevelOutfitLayerDraw> outLayers)
    {
        var viewIdx = LevelActorViewMath.ComputeActorViewOctant(relativeOctant, out var flipX);
        var walkName = LevelActorViewMath.ExpandViewTemplate(plan.WalkTemplate, viewIdx + 1);
        var walkAsset = sprites.TryLoadCachedSprite(walkName)
            ?? sprites.TryLoadCachedSprite(LevelActorViewMath.ExpandViewTemplate(plan.WalkTemplate, 1));

        if (walkAsset == null || walkAsset.Frames.Count == 0)
            return false;

        outLayers.Add(new(walkAsset.GetFrame(animFrame), 0, 0, flipX));
        return true;
    }

    private bool TryAddAttackLayers(
        LevelOutfitSpritePlan plan,
        int animFrame,
        List<LevelOutfitLayerDraw> outLayers,
        bool includeShieldLayer,
        bool includeWeaponLayer)
    {
        var attackAsset = sprites.TryLoadCachedSprite(LevelActorViewMath.ExpandViewTemplate(plan.AttackTemplate, 1));

        if (attackAsset == null || attackAsset.Frames.Count == 0)
            return false;

        var attackIdx = animFrame >= 6 ? animFrame - 6 : animFrame;
        var baseFrame = attackAsset.GetFrame(attackIdx);
        outLayers.Add(new(baseFrame, 0, 0, false));

        if (includeWeaponLayer && plan.HasDrawnWeapon && !string.IsNullOrEmpty(plan.WeaponTemplate))
            TryAppendOverlayLayer(attackAsset, baseFrame, plan.WeaponTemplate, attackIdx, outLayers);

        if (includeShieldLayer && plan.HasDrawnShield && !string.IsNullOrEmpty(plan.ShieldTemplate))
            TryAppendOverlayLayer(attackAsset, baseFrame, plan.ShieldTemplate, attackIdx, outLayers);

        return true;
    }

    private void TryAppendOverlayLayer(
        LevelSpriteAsset baseAsset,
        LevelSpriteFrame baseFrame,
        string overlayTemplate,
        int attackIdx,
        List<LevelOutfitLayerDraw> outLayers)
    {
        var overlayAsset = sprites.TryLoadCachedSprite(LevelActorViewMath.ExpandViewTemplate(overlayTemplate, 1));

        if (overlayAsset == null || overlayAsset.Frames.Count == 0)
            return;

        var overlayFrame = overlayAsset.GetFrame(attackIdx);
        var (heightOffset, lateralShift) = LevelActorViewMath.ComputeLayerOffsets(
            baseAsset, baseFrame, overlayAsset, overlayFrame, false);
        outLayers.Add(new(overlayFrame, heightOffset, lateralShift, false));
    }
}
