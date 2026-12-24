namespace ArenaRE;

/// <summary>Executes HUD button clicks and gameplay hotkeys (subscreens, spells, speed delay, hurt mode, inspect).</summary>
[Level]
public class LevelPlayUiActionController(
    AppAudio audio,
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRenderHelper renderHelper,
    LevelPlayInspector inspector,
    ModernViewportInspector modernInspector,
    LevelPlayCampController camp,
    LevelPlayTransitionController transitions)
{
    private const ushort PendingFlagF4Toggle = 0x0002;
    private const int ShortHudMessageTicks = 10;
    private const int DebugCoordsMessageTicks = 15;

    /// <summary>Dispatches a latched gameplay <see cref="LevelUiAction"/>.</summary>
    public void HandleUiAction(LevelUiAction action) => HandleUiAction(action, false);

    /// <summary>Dispatches a latched gameplay <see cref="LevelUiAction"/> with HUD-bar source metadata.</summary>
    public void HandleUiAction(LevelUiAction action, bool fromHudBar)
    {
        switch (action)
        {
            case LevelUiAction.OptionsMenu:
                renderHelper.OpenModal(ActivePlayModal.Options);
                break;
            case LevelUiAction.CharacterSheet:
                HandleCharacterSheetAction(fromHudBar);
                break;
            case LevelUiAction.Automap:
                transitions.FadeToAutomap();
                break;
            case LevelUiAction.Logbook:
                transitions.FadeToLogbook();
                break;
            case LevelUiAction.WorldMap:
                transitions.FadeToTravelMap(fromHudBar);
                break;
            case LevelUiAction.StatusBox:
                renderHelper.OpenModal(ActivePlayModal.StatusDetail);
                break;
            case LevelUiAction.CastSpell:
                HandleCastSpell();
                break;
            case LevelUiAction.RecastLastSpell:
                HandleRecastLastSpell();
                break;
            case LevelUiAction.Pilfer:
                sim.Doors.ArmPilfering();
                break;
            case LevelUiAction.CampRest:
                camp.HandleCampAction(fromHudBar);
                break;
            case LevelUiAction.AttackSwing:
                sim.Combat.TriggerPlayerAttack(renderHelper.RenderHub.Input.LastSwingSector);
                break;
            case LevelUiAction.UseItem:
                if (HasAnyUsableInventoryItem())
                    renderHelper.OpenModal(ActivePlayModal.UseItemPicker);

                break;
            default:
                HandleUtilityUiAction(action);
                break;
        }
    }

    private bool HasAnyUsableInventoryItem()
    {
        var inv = session.Player.Pack.Inventory;

        for (var i = 0; i < inv.Length; i++)
        {
            if (sim.Magic.ItemHasEffect(i))
                return true;
        }

        return false;
    }

    private void HandleCharacterSheetAction(bool fromHudBar)
    {
        if (sim.Magic.HasPendingCast)
            sim.Magic.ResolvePendingCast(MagicSpellTarget.Player, renderHelper.RenderHub.Input.CursorPosition.X);
        else transitions.FadeToCharSheet(0, ClassicPaletteFade.DefaultFadeOutSteps, ClassicPaletteFade.FastFadeRetraces, fromHudBar);
    }

    private void HandleCastSpell()
    {
        if (session.Player.Identity.CanCastSpells)
        {
            renderHelper.OpenModal(ActivePlayModal.SpellPicker);
            return;
        }

        if (renderHelper.MenuHost.IsModernUiActive)
            sim.Motor.ShowMessage("Your class cannot cast spells.", 45);
    }

    private void HandleUtilityUiAction(LevelUiAction action)
    {
        var render = renderHelper.RenderHub;

        switch (action)
        {
            case LevelUiAction.ToggleCompass:
                render.HudRenderer.CompassVisible = !render.HudRenderer.CompassVisible;
                break;

            case LevelUiAction.ToggleMusicBackend:
                sim.Motor.ShowMessage($"Music backend: {audio.ToggleMusicBackend()}.", 45);
                break;

            case LevelUiAction.ShowCoords:
                var coords = LevelPlayWorldLookup.FormatDebugCoordsMessage(renderHelper.Content, sim.Motor.TileX, sim.Motor.TileY);
                sim.Motor.ShowMessage(coords, DebugCoordsMessageTicks);
                break;

            case LevelUiAction.FrameDelaySlower:
                AdjustFrameDelay(1);
                break;

            case LevelUiAction.FrameDelayFaster:
                AdjustFrameDelay(-1);
                break;

            case LevelUiAction.CycleHurtMode:
                sim.Motor.ShowMessage(render.SkyRenderer.CycleHurtDisplayMode(), ShortHudMessageTicks);
                break;

            case LevelUiAction.ToggleF4Mode:
                session.State.Flags.PendingFlags = (ushort)(session.State.Flags.PendingFlags ^ PendingFlagF4Toggle);
                var f4Msg = renderHelper.Content.Catalog.Tables.Domains.UiScreens.PlayUi.Hud.F4ToggleMessage;
                sim.Motor.ShowMessage(f4Msg, ShortHudMessageTicks);
                break;

            case LevelUiAction.InspectViewport:
                inspector.HandleRightClickViewport(render.Input.LastInspectViewportCursor);
                break;

            case LevelUiAction.ModernInspect:
                modernInspector.HandleCrosshairInspect();
                break;
        }
    }

    private void HandleRecastLastSpell()
    {
        var player = session.Player;

        if (!player.Identity.CanCastSpells)
        {
            if (renderHelper.MenuHost.IsModernUiActive)
                sim.Motor.ShowMessage("Your class cannot cast spells.", 45);

            return;
        }

        var known = player.Pack.KnownSpellIds;

        if (known.Count == 0)
        {
            if (renderHelper.MenuHost.IsModernUiActive)
                sim.Motor.ShowMessage("You do not know any spells.", 45);

            return;
        }

        if ((uint)player.Hud.LastCastSpellSlot >= (uint)known.Count)
            return;

        var spellId = known[player.Hud.LastCastSpellSlot];
        sim.Magic.SelectedSpellId = spellId;
        sim.Magic.TryCastPlayerSpell(spellId);
    }

    private void AdjustFrameDelay(int delta)
    {
        var settings = renderHelper.MenuHost.RenderSettings;
        var prev = settings.FrameDelay;
        var next = Math.Clamp(prev + delta, AppRenderSettings.MinFrameDelay, AppRenderSettings.MaxFrameDelay);
        settings.FrameDelay = next;

        if (next == prev)
            return;

        var hudMsgs = renderHelper.Content.Catalog.Tables.Domains.UiScreens.PlayUi.Hud;
        var speedMsg = delta < 0 ? hudMsgs.GameSpeedFasterMessage : hudMsgs.GameSpeedSlowerMessage;
        sim.Motor.ShowMessage(speedMsg, ShortHudMessageTicks);
    }
}
