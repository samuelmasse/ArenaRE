namespace ArenaRE;

/// <summary>Rolls and finalizes new player characters.</summary>
[World]
public class WorldCharacterGenerator(AppArenaContent content, ArenaRng rng)
{
    private const int StartingHpBonus = 25;
    private const int StartingSpellFireDart = 0x3D;
    private const int StartingSpellLightHeal = 0x3E;

    /// <summary>Rolls home city location ID for the draft's selected province.</summary>
    public void RollHomeLocation(CharacterCreationDraft draft)
    {
        var raceIndex = draft.Identity.RaceIndex;
        draft.Identity.HomeLocationId = (byte)(raceIndex * 32 + rng.RollExclusive(raceIndex == 7 ? 31 : 32));
    }

    /// <summary>Rolls starting gold, 8 base attributes, initial HP, and bonus points into <paramref name="draft"/>.</summary>
    public void RollStats(CharacterCreationDraft draft)
    {
        var chars = content.Catalog.Characters;
        var race = chars.Races[draft.Identity.RaceIndex];
        var cls = chars.Classes[draft.Identity.ClassIndex];
        var raceBase = draft.Identity.IsFemale ? race.FemaleBaseAttrs256 : race.MaleBaseAttrs256;

        draft.StartingGold = rng.Range(50, 200);
        Span<byte> attrs256 = stackalloc byte[WorldPlayer.AttributeCount];

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
        {
            var rolled = rng.RollCappedDice(20);
            var raw256 = (byte)(ArenaRng.ScalePercentTo256Signed(rolled + 1) + raceBase[i]);
            var pct = ArenaRng.Attr256ToPercent(raw256);
            draft.BasePercent[i] = pct;
            draft.CurrentPercent[i] = pct;
            attrs256[i] = ArenaRng.AttrPercentTo256(pct);
        }

        var derived = PlayerDerivedStats.Compute(attrs256);
        var rolledHp = Math.Max(1, rng.RollCappedDice(cls.HitDie) + derived.Vitals.HpMod);
        draft.RolledMaxHp = rolledHp + StartingHpBonus;
        draft.BonusPoints = rng.RollCappedDice(25);
    }

    /// <summary>Resolves the plain starting weapon type ID for <paramref name="classIndex"/> (1..3).</summary>
    public static byte GetStartingWeaponType(int classIndex) =>
        classIndex < 6 ? (byte)1 : classIndex < 12 ? (byte)2 : (byte)3;

    /// <summary>Commits <paramref name="draft"/> to <paramref name="player"/> with starting plain weapon and spells.</summary>
    public void FinalizeCharacter(CharacterCreationDraft draft, WorldPlayer player)
    {
        var id = draft.Identity;
        var cls = content.Catalog.Characters.Classes[id.ClassIndex];
        player.Reset();
        player.Identity.Name = string.IsNullOrWhiteSpace(id.Name) ? "Hero" : id.Name.Trim();
        player.Identity.RaceIndex = id.RaceIndex;
        player.Identity.ClassIndex = id.ClassIndex;
        player.Identity.ClassByte = cls.ClassId;
        player.Identity.IsFemale = id.IsFemale;
        player.Identity.FaceIndex = id.FaceIndex;
        player.Identity.HomeLocationId = id.HomeLocationId;
        player.Status.Gold = draft.StartingGold;
        player.Status.Xp = 700u;

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
        {
            var v256 = ArenaRng.AttrPercentTo256(draft.CurrentPercent[i]);
            player.Attributes.Attrs256[i] = v256;
            player.Attributes.BaseAttrs256[i] = v256;
        }

        player.RecomputeDerivedStats();
        var finalMaxHp = Math.Max(1, draft.RolledMaxHp + player.Vitals.Derived.Vitals.HpMod);
        player.Vitals.MaxHp = finalMaxHp;
        player.Vitals.Hp = finalMaxHp;
        player.Vitals.Fatigue = player.Vitals.Derived.Tiers.MaxFatigue;

        var intelPct = draft.CurrentPercent[(int)PlayerAttribute.Intelligence];
        var (startSp, maxSp) = PlayerXpRules.ComputeStartingSpellPoints(cls, intelPct);
        player.Vitals.MaxSp = maxSp;
        player.Vitals.Sp = startSp;

        var weaponType = GetStartingWeaponType(cls.Index);
        player.Pack.AddItem(ItemFactory.CreatePlainWeapon(weaponType, equipped: false));
        player.ComputeEncumbranceByte();

        if (cls.CanCastMagic)
        {
            player.Pack.KnownSpellIds.Add(StartingSpellFireDart);
            player.Pack.KnownSpellIds.Add(StartingSpellLightHeal);
        }
    }
}
