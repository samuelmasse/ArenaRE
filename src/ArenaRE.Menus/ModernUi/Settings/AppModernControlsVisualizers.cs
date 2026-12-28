namespace ArenaRE;

/// <summary>Builds pure-UI-node analog visualizers (trigger hysteresis bar, stick deadzone grid, look curve graph).</summary>
[App]
public class AppModernControlsVisualizers(ArenaRetroStyle style)
{
    private const int CurveSamples = 18;
    private const int StickGridCells = 11;

    /// <summary>Adds a visual Trigger Threshold hysteresis bar showing deadzone, release, and active zones.</summary>
    public void AddTriggerHysteresisBar(EntMut parent, Func<Vec2> readThreshold)
    {
        Node(parent, out var bar)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 26f))
            .ColorV(ArenaRetroPalette.RecessedBlack);
        ArenaRetroStyle.AddSolidBorder(bar, ArenaRetroPalette.SlotGoldBorder, 1.5f);
        {
            Node(bar)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Left | Alignment.Vertical)
                .SizeRelativeF(() => (Math.Clamp(readThreshold().X, 0.05f, 0.95f), 0.78f))
                .ColorV(new(0.45f, 0.34f, 0.12f, 1f));

            Node(bar)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Left | Alignment.Vertical)
                .SizeRelativeF(() => (Math.Clamp(readThreshold().Y, 0.01f, 0.9f), 0.78f))
                .ColorV(new(0.14f, 0.14f, 0.18f, 1f));

            Node(bar)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Right | Alignment.Vertical)
                .SizeRelativeF(() => (1f - Math.Clamp(readThreshold().X, 0.05f, 0.95f), 0.78f))
                .ColorV(new(0.14f, 0.56f, 0.22f, 1f));

            Node(bar)
                .IsFloatingV(true)
                .SizeRelativeV((1f, 1f))
                .FontV(style.Fonts.Mono)
                .FontSizeV(12)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.FocusText)
                .TextF(() =>
                {
                    var t = readThreshold();
                    return $"Release {(int)MathF.Round(t.Y * 100f)}%  |  Press {(int)MathF.Round(t.X * 100f)}% -> Active";
                });
        }
    }

    /// <summary>Adds a pixel-grid deadzone visualizer reflecting inner/outer deadzones and Radial vs Axial mode.</summary>
    public void AddStickDeadzoneVisualizer(EntMut parent, Func<Vec2> readDeadzone, Func<InputDeadzoneMode> readMode)
    {
        const float boxSize = 77f;
        const float cell = boxSize / StickGridCells;

        Node(parent, out var frame)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((boxSize, boxSize))
            .ColorV(ArenaRetroPalette.RecessedBlack);
        ArenaRetroStyle.AddSolidBorder(frame, ArenaRetroPalette.SlotGoldBorder, 1.5f);

        for (var gy = 0; gy < StickGridCells; gy++)
        {
            for (var gx = 0; gx < StickGridCells; gx++)
            {
                var nx = (gx + 0.5f) / StickGridCells * 2f - 1f;
                var ny = (gy + 0.5f) / StickGridCells * 2f - 1f;
                Node(frame)
                    .IsFloatingV(true)
                    .OffsetV((gx * cell, gy * cell))
                    .SizeRelativeV(Vec2.Zero)
                    .SizeV((cell - 1f, cell - 1f))
                    .ColorF(() => EvaluateDeadzoneCellColor(nx, ny, readDeadzone(), readMode()));
            }
        }
    }

    /// <summary>Adds a pixel-plotted Look Response Curve graph showing the live power curve against a linear reference.</summary>
    public void AddLookCurveGraph(EntMut parent, Func<float> readExponent)
    {
        const float width = 180f;
        const float height = 96f;

        Node(parent, out var box)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((width, height))
            .ColorV(ArenaRetroPalette.RecessedBlack);
        ArenaRetroStyle.AddSolidBorder(box, ArenaRetroPalette.SlotGoldBorder, 1.5f);

        for (var i = 0; i < CurveSamples; i++)
        {
            var t = (i + 0.5f) / CurveSamples;
            var px = 8f + t * (width - 16f);
            var linearPy = height - 8f - t * (height - 16f);

            Node(box)
                .IsFloatingV(true)
                .OffsetV((px, linearPy))
                .SizeRelativeV(Vec2.Zero)
                .SizeV((4f, 2f))
                .ColorV(new(0.45f, 0.36f, 0.16f, 0.7f));

            Node(box)
                .IsFloatingV(true)
                .OffsetF(() =>
                {
                    var y = MathF.Pow(t, Math.Clamp(readExponent(), 0.5f, 4f));
                    return (px, height - 8f - y * (height - 16f));
                })
                .SizeRelativeV(Vec2.Zero)
                .SizeV((5f, 4f))
                .ColorV(ArenaRetroPalette.ArenaGreen);
        }

        Node(box)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Top | Alignment.Left)
            .OffsetV((8f, 6f))
            .SizeRelativeV(Vec2.Zero)
            .SizeV((90f, 16f))
            .FontV(style.Fonts.Mono)
            .FontSizeV(11)
            .TextAlignmentV(Alignment.Top | Alignment.Left)
            .TextColorV(ArenaRetroPalette.MutedGold)
            .TextF(() => $"Exp {readExponent():0.00}");
    }

    private static Vec4 EvaluateDeadzoneCellColor(float nx, float ny, Vec2 dz, InputDeadzoneMode mode)
    {
        var radial = MathF.Sqrt(nx * nx + ny * ny);
        var metric = mode == InputDeadzoneMode.Axial ? MathF.Max(MathF.Abs(nx), MathF.Abs(ny)) : radial;

        if (metric > dz.Y) return new(0.06f, 0.06f, 0.09f, 1f);
        if (metric <= dz.X) return new(0.55f, 0.18f, 0.14f, 0.9f);
        return new(0.14f, 0.44f, 0.20f, 0.85f);
    }
}
