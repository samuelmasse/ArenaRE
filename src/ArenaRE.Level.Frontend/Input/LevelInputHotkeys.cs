namespace ArenaRE;

/// <summary>Pure classic 9-zone viewport movement, hotkey dispatch, and HUD bar hit-testing rules.</summary>
public static class LevelInputHotkeys
{
    private static readonly Box2i[] ViewportRegions =
    [
        new(new(0, 0), new(135, 40)),
        new(new(136, 0), new(185, 40)),
        new(new(186, 0), new(319, 40)),
        new(new(0, 41), new(86, 115)),
        new(new(87, 41), new(234, 115)),
        new(new(235, 41), new(319, 115)),
        new(new(0, 116), new(135, 146)),
        new(new(136, 116), new(185, 146)),
        new(new(186, 116), new(319, 146)),
    ];

    /// <summary>Resolves the 0..8 viewport cursor region containing <paramref name="pos"/>.</summary>
    public static int FindViewportRegion(Vec2i pos)
    {
        for (var i = 0; i < ViewportRegions.Length; i++)
        {
            if (Contains(ViewportRegions[i], pos))
                return i;
        }

        return 4;
    }

    /// <summary>Applies continuous 9-zone mouse movement inside <paramref name="region"/>.</summary>
    public static void ApplyMouseRegionMovement(int region, Vec2i pos, ref float forward, ref float strafe, ref float turn)
    {
        var r = ViewportRegions[region];
        var w = Math.Max(1f, r.Max.X - r.Min.X);
        var h = Math.Max(1f, r.Max.Y - r.Min.Y);

        switch (region)
        {
            case 0:
                forward += Math.Clamp((r.Max.Y - pos.Y) / h, 0.25f, 1f);
                turn -= Math.Clamp((r.Max.X - pos.X) / w, 0.20f, 1f);
                break;

            case 1:
                forward += Math.Clamp((r.Max.Y - pos.Y) / h, 0.25f, 1f);
                break;

            case 2:
                forward += Math.Clamp((r.Max.Y - pos.Y) / h, 0.25f, 1f);
                turn += Math.Clamp((pos.X - r.Min.X) / w, 0.20f, 1f);
                break;

            case 3:
                turn -= Math.Clamp((r.Max.X - pos.X) / w, 0.20f, 1f);
                break;

            case 5:
                turn += Math.Clamp((pos.X - r.Min.X) / w, 0.20f, 1f);
                break;

            case 6:
                strafe -= Math.Clamp((r.Max.X - pos.X) / w, 0.25f, 1f);
                break;

            case 7:
                forward -= Math.Clamp((pos.Y - r.Min.Y) / h, 0.25f, 1f);
                break;

            case 8:
                strafe += Math.Clamp((pos.X - r.Min.X) / w, 0.25f, 1f);
                break;
        }
    }

    /// <summary>Polls classic Arena single-press level hotkeys in canonical priority order.</summary>
    public static LevelUiAction PollHotkeys(AppControls controls)
    {
        var detailStep = controls.DetailLevel.DigitalStep;

        if (detailStep < 0)
            return LevelUiAction.DetailDecrease;

        if (detailStep > 0)
            return LevelUiAction.DetailIncrease;

        if (controls.DetailCycle.WasPressed)
            return LevelUiAction.DetailCycle;

        if (controls.CycleHurtMode.WasPressed)
            return LevelUiAction.CycleHurtMode;

        if (controls.ToggleF4Mode.WasPressed)
            return LevelUiAction.ToggleF4Mode;

        if (controls.OptionsMenu.WasPressed)
            return LevelUiAction.OptionsMenu;

        if (controls.ToggleWeapon.WasPressed)
            return LevelUiAction.ToggleWeapon;

        if (controls.RecastLastSpell.WasPressed)
            return LevelUiAction.RecastLastSpell;

        if (controls.CastSpell.WasPressed)
            return LevelUiAction.CastSpell;

        if (controls.Pilfer.WasPressed)
            return LevelUiAction.Pilfer;

        if (controls.StatusBox.WasPressed)
            return LevelUiAction.StatusBox;

        if (controls.UseItem.WasPressed)
            return LevelUiAction.UseItem;

        return PollSecondaryHotkeys(controls);
    }

    /// <summary>Dispatches a left-release click over the bottom HUD button bar.</summary>
    public static LevelUiAction PollHudButtonClick(Vec2i cursorPos)
    {
        if (Contains(LevelClassicHudRenderer.PortraitButtonRect, cursorPos))
            return LevelUiAction.CharacterSheet;

        if (Contains(LevelClassicHudRenderer.WeaponButtonRect, cursorPos))
            return LevelUiAction.ToggleWeapon;

        if (Contains(LevelClassicHudRenderer.MapButtonRect, cursorPos))
            return LevelUiAction.Automap;

        if (Contains(LevelClassicHudRenderer.ThiefButtonRect, cursorPos))
            return LevelUiAction.Pilfer;

        if (Contains(LevelClassicHudRenderer.StatusButtonRect, cursorPos))
            return LevelUiAction.StatusBox;

        if (Contains(LevelClassicHudRenderer.SpellButtonRect, cursorPos))
            return LevelUiAction.CastSpell;

        if (Contains(LevelClassicHudRenderer.LogbookButtonRect, cursorPos))
            return LevelUiAction.Logbook;

        if (Contains(LevelClassicHudRenderer.UseItemButtonRect, cursorPos))
            return LevelUiAction.UseItem;

        if (Contains(LevelClassicHudRenderer.CampButtonRect, cursorPos))
            return LevelUiAction.CampRest;

        return LevelUiAction.None;
    }

    /// <summary>Dispatches a right-release click over the bottom HUD button bar.</summary>
    public static LevelUiAction PollHudRightClick(Vec2i cursorPos)
    {
        if (Contains(LevelClassicHudRenderer.SpellButtonRect, cursorPos))
            return LevelUiAction.RecastLastSpell;

        if (Contains(LevelClassicHudRenderer.MapButtonRect, cursorPos))
            return LevelUiAction.WorldMap;

        return PollHudButtonClick(cursorPos);
    }

    /// <summary>Returns whether <paramref name="point"/> lies within inclusive bounds <paramref name="bounds"/>.</summary>
    public static bool Contains(Box2i bounds, Vec2i point) =>
        point.X >= bounds.Min.X && point.Y >= bounds.Min.Y && point.X <= bounds.Max.X && point.Y <= bounds.Max.Y;

    private static LevelUiAction PollSecondaryHotkeys(AppControls controls)
    {
        if (controls.WorldMap.WasPressed)
            return LevelUiAction.WorldMap;

        if (controls.Automap.WasPressed)
            return LevelUiAction.Automap;

        if (controls.CharacterSheet.WasPressed)
            return LevelUiAction.CharacterSheet;

        if (controls.ToggleCompass.WasPressed)
            return LevelUiAction.ToggleCompass;

        if (controls.Logbook.WasPressed)
            return LevelUiAction.Logbook;

        if (controls.CampRest.WasPressed)
            return LevelUiAction.CampRest;

        if (controls.Talk.WasPressed)
            return LevelUiAction.Talk;

        if (controls.ToggleMusicBackend.WasPressed)
            return LevelUiAction.ToggleMusicBackend;

        return LevelUiAction.None;
    }
}
