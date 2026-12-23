namespace ArenaRE;

/// <summary>Polls keyboard navigation, scroll arrows, scrollbar clicks, and row selection on classic picker lists.</summary>
[Level]
public class LevelPlayListSelectionPoller(
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper)
{
    /// <summary>Polls list navigation and returns the confirmed row index, or <c>-1</c> when no row was chosen.</summary>
    public int PollListSelection(int count, bool requireDoubleClick)
    {
        if (count <= 0)
            return -1;

        var menuHost = renderHelper.MenuHost;
        var controls = menuHost.Controls;
        var mouse = menuHost.Mouse;
        var layout = renderHelper.ModalRenderer.Hits.ListLayout;
        var vis = Math.Max(1, layout.VisibleRows);
        var maxScroll = Math.Max(0, count - vis);
        ref var sel = ref runtime.Core.Selection;

        ApplyListKeyNavigation(controls, count, vis, ref sel);
        var mouseChosen = menuHost.CanAcceptRawClick
            ? PollListMouse(mouse, in layout, count, vis, requireDoubleClick, ref sel)
            : int.MinValue;

        if (mouseChosen != int.MinValue)
            return mouseChosen;

        sel.ListScroll = Math.Clamp(sel.ListScroll, 0, maxScroll);
        sel.ListSelected = Math.Clamp(sel.ListSelected, 0, count - 1);
        return controls.MenuConfirm.WasPressed || controls.MenuAdvance.WasPressed ? sel.ListSelected : -1;
    }

    private static void ApplyListKeyNavigation(
        AppControls controls,
        int count,
        int vis,
        ref PlayModalSelectionState sel)
    {
        var keyMoved = false;
        var stepY = controls.MenuNavigate.DigitalStep.Y;
        var pageStep = controls.MenuPage.DigitalStep;

        if (stepY < 0 && sel.ListSelected > 0)
        {
            sel.ListSelected--;
            keyMoved = true;
        }
        else if (stepY > 0 && sel.ListSelected + 1 < count)
        {
            sel.ListSelected++;
            keyMoved = true;
        }
        else if (pageStep < 0)
        {
            sel.ListSelected = Math.Max(0, sel.ListSelected - Math.Max(1, vis - 1));
            keyMoved = true;
        }
        else if (pageStep > 0)
        {
            sel.ListSelected = Math.Min(count - 1, sel.ListSelected + Math.Max(1, vis - 1));
            keyMoved = true;
        }
        else if (controls.MenuHome.WasPressed)
        {
            sel.ListSelected = 0;
            keyMoved = true;
        }
        else if (controls.MenuEnd.WasPressed)
        {
            sel.ListSelected = count - 1;
            keyMoved = true;
        }

        if (!keyMoved)
            return;

        if (sel.ListSelected < sel.ListScroll)
            sel.ListScroll = sel.ListSelected;
        else if (sel.ListSelected >= sel.ListScroll + vis)
            sel.ListScroll = sel.ListSelected - vis + 1;
    }

    private int PollListMouse(
        RootMouse mouse,
        in ArenaListWindowLayout layout,
        int count,
        int vis,
        bool requireDoubleClick,
        ref PlayModalSelectionState sel)
    {
        var cursor = renderHelper.RenderHub.Input.CursorPosition;

        if (mouse.IsMainPressed())
            return PollListMousePress(cursor, in layout, count, vis, requireDoubleClick, ref sel);

        if (!mouse.IsMainDown())
        {
            sel.ArrowRepeatCountdown = 0;
            return int.MinValue;
        }

        return PollListMouseHold(cursor, in layout, count, vis, ref sel);
    }

    private static int PollListMousePress(
        Vec2i cursor,
        in ArenaListWindowLayout layout,
        int count,
        int vis,
        bool requireDoubleClick,
        ref PlayModalSelectionState sel)
    {
        if (AppMenuHost.ContainsInclusive(layout.UpRect, cursor))
        {
            sel.ArrowRepeatCountdown = 2;
            StepListSelectionUp(ref sel);
            return -1;
        }

        if (AppMenuHost.ContainsInclusive(layout.DownRect, cursor))
        {
            sel.ArrowRepeatCountdown = 2;
            StepListSelectionDown(count, vis, ref sel);
            return -1;
        }

        sel.ArrowRepeatCountdown = 0;

        if (AppUiToolkit.TryHandleScrollbarClick(layout, cursor, count, ref sel.ListScroll))
        {
            sel.ListSelected = Math.Clamp(sel.ListSelected, sel.ListScroll, Math.Min(count - 1, sel.ListScroll + vis - 1));
            return -1;
        }

        var row = layout.HitTestRow(cursor);

        if (row >= 0 && sel.ListScroll + row < count)
        {
            var clickedIdx = sel.ListScroll + row;

            if (requireDoubleClick && clickedIdx != sel.ListSelected)
            {
                sel.ListSelected = clickedIdx;
                return -1;
            }

            return clickedIdx;
        }

        return int.MinValue;
    }

    private static int PollListMouseHold(
        Vec2i cursor,
        in ArenaListWindowLayout layout,
        int count,
        int vis,
        ref PlayModalSelectionState sel)
    {
        if (AppMenuHost.ContainsInclusive(layout.UpRect, cursor))
        {
            if (sel.ArrowRepeatCountdown > 1)
            {
                sel.ArrowRepeatCountdown--;
                return -1;
            }

            sel.ArrowRepeatCountdown = 2;
            StepListSelectionUp(ref sel);
            return -1;
        }

        if (AppMenuHost.ContainsInclusive(layout.DownRect, cursor))
        {
            if (sel.ArrowRepeatCountdown > 1)
            {
                sel.ArrowRepeatCountdown--;
                return -1;
            }

            sel.ArrowRepeatCountdown = 2;
            StepListSelectionDown(count, vis, ref sel);
            return -1;
        }

        if (AppMenuHost.ContainsInclusive(layout.ScrollbarRect, cursor)
            && AppUiToolkit.TryHandleScrollbarClick(layout, cursor, count, ref sel.ListScroll))
        {
            sel.ListSelected = Math.Clamp(sel.ListSelected, sel.ListScroll, Math.Min(count - 1, sel.ListScroll + vis - 1));
        }

        return int.MinValue;
    }

    private static void StepListSelectionUp(ref PlayModalSelectionState sel)
    {
        if (sel.ListSelected <= 0)
            return;

        sel.ListSelected--;

        if (sel.ListSelected < sel.ListScroll)
            sel.ListScroll = sel.ListSelected;
    }

    private static void StepListSelectionDown(int count, int vis, ref PlayModalSelectionState sel)
    {
        if (sel.ListSelected >= count - 1)
            return;

        sel.ListSelected++;

        if (sel.ListSelected >= sel.ListScroll + vis && sel.ListScroll + vis < count)
            sel.ListScroll++;
    }
}
