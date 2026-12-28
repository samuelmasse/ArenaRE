namespace ArenaRE;

/// <summary>Drives keyboard/gamepad navigation, search text capture, and modal Escape/B unwinding for Modern Controls.</summary>
[App]
public class AppModernControlsNavDriver(
    RootKeyboard keyboard,
    AppModernControls modernControls,
    ModernMenuFocus menuFocus,
    AppModernControlsData data)
{
    private const int MaxSearchChars = 32;

    /// <summary>Updates data, processes search text entry, and polls keyboard/gamepad navigation.</summary>
    public void Update(bool pollInput)
    {
        data.EnsureInitializedAndRefresh();

        if (!pollInput || data.IsCapturing)
            return;

        if (data.IsSearchFocused) { PollSearchInput(); return; }

        if (data.Modals.ConfirmResetKind != AppModernControlsResetKind.None)
        {
            if (modernControls.MenuConfirm.WasPressed) data.Modals.ConfirmReset(true, data.IsModernProfile);
            else if (modernControls.MenuCancel.WasPressed) data.Modals.ConfirmReset(false, data.IsModernProfile);
            return;
        }

        if (data.HasConflict) { PollConflictModal(); return; }
        if (PollLayeredModals()) return;

        if (modernControls.MenuCancel.WasPressed)
        {
            if (data.IsAdvancedSettingsOpen) data.SetAdvancedSettingsOpen(false);
            else data.Close();
            return;
        }

        if (modernControls.MenuTabPrev.WasPressed || modernControls.MenuTabNext.WasPressed)
            data.SetSettingsTab(!data.IsSettingsTab);

        if (data.IsControllerScreen && !data.IsSettingsTab) PollControllerList();
        else if (!data.IsControllerScreen && !data.IsSettingsTab) PollKbmList();
    }

    private void PollSearchInput()
    {
        if (keyboard.IsKeyPressed(Keys.Escape) || keyboard.IsKeyPressed(Keys.Enter) || keyboard.IsKeyPressed(Keys.KeypadEnter))
        {
            data.BlurSearch();
            return;
        }

        var cur = data.SearchQuery;

        if (keyboard.IsKeyPressedRepeated(Keys.Backspace) && cur.Length > 0)
            cur = cur[..^1];

        for (var i = 0; i < keyboard.Text.Count; i++)
        {
            var rune = keyboard.Text[i];

            if (rune.Value is >= 32 and <= 126 && cur.Length < MaxSearchChars)
                cur += (char)rune.Value;
        }

        data.SetSearchQuery(cur);
    }

    private void PollConflictModal()
    {
        var dx = modernControls.MenuNavigate.DigitalStep.X;

        if (dx != 0)
            data.Modals.StepConflictOption(dx);

        if (modernControls.MenuConfirm.WasPressed) data.Modals.ResolveConflict(data.Modals.ConflictOption);
        else if (modernControls.MenuCancel.WasPressed) data.Modals.ResolveConflict(3);
    }

    private bool PollLayeredModals()
    {
        if (data.Modals.IsCatalogOpen)
        {
            if (modernControls.MenuCancel.WasPressed) data.Modals.CloseCatalog();
            if (modernControls.MenuNavigate.DigitalStep.Y is var dy and not 0) data.Modals.StepCatalogScroll(dy);
            return true;
        }

        if (data.Modals.BindingSlot >= 0)
        {
            if (modernControls.MenuCancel.WasPressed) data.Modals.CloseBinding();
            return true;
        }

        if (data.Modals.ActionTarget.HasValue)
        {
            if (modernControls.MenuCancel.WasPressed)
            {
                if (data.Modals.IsActionAdvancedOpen) data.Modals.SetActionAdvanced(false);
                else data.Modals.CloseAll();
            }

            return true;
        }

        return false;
    }

    private void PollKbmList()
    {
        var step = modernControls.MenuNavigate.DigitalStep;

        if (step.Y != 0)
            data.StepKbmSelection(step.Y);

        if (!modernControls.MenuConfirm.WasPressed || !menuFocus.ShowFocusHighlight)
            return;

        var abs = data.KbmScroll.SelectedAbs;

        if ((uint)abs >= (uint)data.KbmRows.Count)
            return;

        var row = data.KbmRows[abs];

        if (row.IsSubRow)
            data.BeginRebindStep(row.Definition.Id, FindFirstKbmComposite(row.Definition), row.StepIndex);
        else if (row.IsExpandable)
            data.ToggleExpanded(row.Definition.Id);
        else data.OpenActionModal(row.Definition.Id);
    }

    private void PollControllerList()
    {
        var vis = data.GetPadVisibleCount();
        var step = modernControls.MenuNavigate.DigitalStep;

        if (step.Y != 0 && vis > 0)
            data.SetPadSelectedSlot(menuFocus.StepWrapping(data.PadSelectedSlot, step.Y, vis));
        else if (step.X != 0 && vis > AppModernControlsData.PadRowsPerColumn)
        {
            var next = data.PadSelectedSlot < AppModernControlsData.PadRowsPerColumn
                ? Math.Min(vis - 1, data.PadSelectedSlot + AppModernControlsData.PadRowsPerColumn)
                : data.PadSelectedSlot - AppModernControlsData.PadRowsPerColumn;
            data.SetPadSelectedSlot(next);
        }

        if (modernControls.MenuAdjust.DigitalStep is var adj and not 0)
            data.StepPadPage(adj);

        var focused = data.GetPadActionAt(data.PadSelectedSlot);

        if (focused == null)
            return;

        if (modernControls.MenuConfirm.WasPressed && menuFocus.ShowFocusHighlight)
            BeginPadPrimaryRebind(focused);
        else if (modernControls.MenuSecondary.WasPressed)
            data.BeginRebind(focused.Id, -1, focused.Kind is InputActionKind.Axis or InputActionKind.Vector2);
        else if (modernControls.MenuTertiary.WasPressed)
            RemoveFirstPadBinding(focused);
        else if (modernControls.MenuStart.WasPressed)
            data.OpenActionModal(focused.Id);
    }

    private void BeginPadPrimaryRebind(InputActionDefinition def)
    {
        var slot = -1;

        for (var i = 0; i < def.Bindings.Length; i++)
        {
            if (def.Bindings[i].IsGamepad) { slot = i; break; }
        }

        data.BeginRebind(def.Id, slot, def.Kind is InputActionKind.Axis or InputActionKind.Vector2);
    }

    private void RemoveFirstPadBinding(InputActionDefinition def)
    {
        for (var i = 0; i < def.Bindings.Length; i++)
        {
            if (def.Bindings[i].IsGamepad)
            {
                data.Menu.RemoveBinding(def.Id, i);
                return;
            }
        }
    }

    private static int FindFirstKbmComposite(InputActionDefinition def)
    {
        for (var i = 0; i < def.Bindings.Length; i++)
        {
            if (!def.Bindings[i].IsGamepad && def.Bindings[i].Kind is InputBindingKind.AxisComposite or InputBindingKind.Vector2Composite)
                return i;
        }

        return -1;
    }
}
