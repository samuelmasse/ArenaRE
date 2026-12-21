namespace ArenaRE;

/// <summary>Executes HUD button clicks and gameplay hotkeys (subscreens, spells, detail rings, hurt mode, talk, inspect).</summary>
[Level]
public class LevelPlayUiActionController(
    AppAudio audio,
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRenderHelper renderHelper,
    LevelPlayInspector inspector,
    LevelPlayCampController camp,
    LevelPlayViewportClickController viewportClick,
    LevelPlayTransitionController transitions)
{
    private const ushort PendingFlagF4Toggle = 0x0002;

    private static readonly int[] DetailCycleStops = [6, 11, 16, 21, 26];

    /// <summary>Dispatches a latched gameplay <see cref="LevelUiAction"/>.</summary>
    public void HandleUiAction(LevelUiAction action)
    {
        switch (action)
        {
            case LevelUiAction.OptionsMenu:
                renderHelper.OpenModal(ActivePlayModal.Options);
                break;
            case LevelUiAction.CharacterSheet:
                HandleCharacterSheetAction();
                break;
            case LevelUiAction.Automap:
                transitions.FadeToAutomap();
                break;
            case LevelUiAction.Logbook:
                transitions.FadeToLogbook();
                break;
            case LevelUiAction.WorldMap:
                if (sim.Ai.HasHostileEnemiesNearby())
                    sim.Motor.ShowMessage("Cannot travel while enemies are nearby!", 45);
                else transitions.FadeToTravelMap();
                break;
            case LevelUiAction.StatusBox:
                renderHelper.OpenModal(ActivePlayModal.StatusDetail);
                break;
            case LevelUiAction.CastSpell:
                if (session.Player.Identity.CanCastSpells)
                    renderHelper.OpenModal(ActivePlayModal.SpellPicker);
                else sim.Motor.ShowMessage("Your class cannot cast spells.", 45);
                break;
            case LevelUiAction.RecastLastSpell:
                HandleRecastLastSpell();
                break;
            case LevelUiAction.Pilfer:
                sim.Doors.ArmPilfering();
                break;
            case LevelUiAction.CampRest:
                camp.HandleCampAction();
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

    private void HandleCharacterSheetAction()
    {
        if (sim.Magic.HasPendingCast && sim.Magic.PendingTargetKind == MagicCastTargetKind.Touch)
            sim.Magic.ResolvePendingCast(MagicSpellTarget.Player);
        else transitions.FadeToCharSheet(0, ClassicPaletteFade.DefaultFadeOutSteps, ClassicPaletteFade.FastFadeRetraces);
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

            case LevelUiAction.DetailCycle:
                HandleF2DetailOrCoords();
                break;

            case LevelUiAction.DetailDecrease:
                AdjustDetailRings(-1);
                break;

            case LevelUiAction.DetailIncrease:
                AdjustDetailRings(1);
                break;

            case LevelUiAction.CycleHurtMode:
                sim.Motor.ShowMessage(render.SkyRenderer.CycleHurtDisplayMode(), 45);
                break;

            case LevelUiAction.ToggleF4Mode:
                session.State.Flags.PendingFlags = (ushort)(session.State.Flags.PendingFlags ^ PendingFlagF4Toggle);
                sim.Motor.ShowMessage(renderHelper.Content.Catalog.Tables.Domains.UiScreens.PlayUi.Hud.F4ToggleMessage, 45);
                break;

            case LevelUiAction.Talk:
                if (!viewportClick.TryTalkToNearbyTownsfolk())
                    sim.Motor.ShowMessage("No one is close enough to talk to.", 40);

                break;

            case LevelUiAction.HudRightClickInfo:
                inspector.HandleHudRightClickInfo(render.Input.LastRightClickedHudButton);
                break;

            case LevelUiAction.InspectViewport:
                inspector.HandleInspectViewport(render.Input.LastInspectCursor);
                break;
        }
    }

    private void HandleRecastLastSpell()
    {
        var player = session.Player;

        if (!player.Identity.CanCastSpells)
        {
            sim.Motor.ShowMessage("Your class cannot cast spells.", 45);
            return;
        }

        var known = player.Pack.KnownSpellIds;

        if (known.Count == 0)
        {
            sim.Motor.ShowMessage("You do not know any spells.", 45);
            return;
        }

        int spellId;

        if ((uint)player.Hud.LastCastSpellSlot < (uint)known.Count)
        {
            spellId = known[player.Hud.LastCastSpellSlot];
        }
        else if (known.Contains(sim.Magic.SelectedSpellId))
        {
            spellId = sim.Magic.SelectedSpellId;
            player.Hud.LastCastSpellSlot = known.IndexOf(spellId);
        }
        else
        {
            spellId = known[0];
            player.Hud.LastCastSpellSlot = 0;
        }

        sim.Magic.SelectedSpellId = spellId;
        sim.Magic.TryCastPlayerSpell(spellId);
    }

    private void HandleF2DetailOrCoords()
    {
        var render = renderHelper.RenderHub;

        if (render.Input.IsShiftHeld)
        {
            var msg = LevelPlayWorldLookup.FormatDebugCoordsMessage(renderHelper.Content, sim.Motor.TileX, sim.Motor.TileY);
            sim.Motor.ShowMessage(msg, 55);
            return;
        }

        var cur = render.Renderer3D.DetailRings;
        var next = DetailCycleStops[0];

        for (var i = 0; i < DetailCycleStops.Length; i++)
        {
            if (DetailCycleStops[i] > cur)
            {
                next = DetailCycleStops[i];
                break;
            }
        }

        render.Renderer3D.DetailRings = next;
        renderHelper.SyncAudioDetailFromRings(audio);
        var coords = LevelPlayWorldLookup.FormatDebugCoordsMessage(renderHelper.Content, sim.Motor.TileX, sim.Motor.TileY);
        sim.Motor.ShowMessage($"Detail: {next}  ({coords})", 50);
    }

    private void AdjustDetailRings(int delta)
    {
        var r3d = renderHelper.RenderHub.Renderer3D;
        var prev = r3d.DetailRings;
        var next = Math.Clamp(prev + delta, LevelClassic3DRenderer.MinDetailRings, LevelClassic3DRenderer.MaxDetailRings);
        r3d.DetailRings = next;
        renderHelper.SyncAudioDetailFromRings(audio);

        if (next == prev)
        {
            var limitMsg = delta < 0 ? $"Detail at minimum ({next})." : $"Detail at maximum ({next}).";
            sim.Motor.ShowMessage(limitMsg, 35);
            return;
        }

        var hudMsgs = renderHelper.Content.Catalog.Tables.Domains.UiScreens.PlayUi.Hud;
        var detailMsg = delta < 0 ? hudMsgs.DetailDownMessage : hudMsgs.DetailUpMessage;
        sim.Motor.ShowMessage($"{detailMsg} ({next})", 40);
    }
}
