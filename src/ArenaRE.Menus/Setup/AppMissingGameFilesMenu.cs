namespace ArenaRE;

/// <summary>Guided first-run <see cref="AlvorKit"/> Blend UI screen shown when Arena game files are not found.</summary>
[App]
public class AppMissingGameFilesMenu(RootBlendUi bl)
{
    /// <summary>Mounts the missing-files setup panel under <paramref name="root"/> and returns its root container.</summary>
    public EntMut Create(EntMut root, AppMissingGameFilesProps props)
    {
        var accent = new Vec4(0.74f, 0.56f, 0.24f, 1f);

        Node(root, out var backdrop)
            .Mutate(bl.S.Board)
            .ColorV(bl.S.Palette.AppBackground)
            .IsSelectableV(true)
            .IsSilentFocusableV(true);
        {
            Node(backdrop, out var card)
                .Mutate(bl.S.ModalPanel)
                .InnerSizingV(InnerSizing.None)
                .SizeV((600f, 0f))
                .SizeInnerSumRelativeV((0f, 1f));
            {
                Node(card)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 2f))
                    .ColorV(accent);

                Node(card, out var titleBar)
                    .Mutate(bl.S.HeaderStrip)
                    .SizeV((0f, 36f))
                    .PaddingV((16f, 0f, 16f, 0f));
                {
                    Node(titleBar)
                        .Mutate(bl.S.EmphasisText)
                        .SizeWeightV(1f)
                        .SizeRelativeV((1f, 1f))
                        .FontSizeV(14)
                        .TextV("ArenaRE — Arena Game Files Not Found");

                    Node(titleBar)
                        .Mutate(bl.S.MutedLabel)
                        .SizeWeightTypeV(SizeWeightType.Self)
                        .AlignmentV(Alignment.Vertical)
                        .TextV("Clean-Room Engine");
                }

                Node(card, out var body)
                    .SizeRelativeV((1f, 0f))
                    .SizeInnerSumRelativeV((0f, 1f))
                    .InnerLayoutV(InnerLayout.VerticalList)
                    .PaddingV((20f, 18f, 20f, 18f))
                    .InnerSpacingV(14f);
                {
                    if (!string.IsNullOrWhiteSpace(props.RequestedDirectory))
                    {
                        Node(body, out var errorBanner)
                            .SizeRelativeV((1f, 0f))
                            .SizeInnerSumRelativeV((0f, 1f))
                            .InnerLayoutV(InnerLayout.VerticalList)
                            .PaddingV((12f, 9f, 12f, 9f))
                            .ColorV(bl.S.Palette.ActiveSurface)
                            .Mutate(bl.S.Border);
                        {
                            Node(errorBanner)
                                .Mutate(bl.S.EmphasisText)
                                .SizeRelativeV((1f, 0f))
                                .SizeTextRelativeV((0f, 1f))
                                .TextWrapV(true)
                                .TextV($"Requested directory '{props.RequestedDirectory}' does not contain ACD.EXE and GLOBAL.BSA.");
                        }
                    }

                    Node(body)
                        .Mutate(bl.S.Text)
                        .FontSizeV(13)
                        .SizeRelativeV((1f, 0f))
                        .SizeTextRelativeV((0f, 1f))
                        .TextWrapV(true)
                        .TextV("ArenaRE does not include copyrighted Elder Scrolls: Arena files. Install The Elder Scrolls: Arena " +
                            "(Free on Steam — detected automatically), or copy your ARENA folder into the My Games directory below.");

                    Node(body, out var folderSection)
                        .SizeRelativeV((1f, 0f))
                        .SizeInnerSumRelativeV((0f, 1f))
                        .InnerLayoutV(InnerLayout.VerticalList)
                        .InnerSpacingV(6f);
                    {
                        Node(folderSection)
                            .Mutate(bl.S.MutedLabel)
                            .TextV("MY GAMES ARENA FOLDER (CREATED AUTOMATICALLY)");

                        Node(folderSection, out var pathRow)
                            .Mutate(bl.S.HorizontalRow)
                            .SizeV((0f, bl.S.Metrics.ButtonHeight))
                            .InnerSpacingV(8f);
                        {
                            Node(pathRow)
                                .Mutate(bl.S.Field)
                                .SizeWeightV(1f)
                                .SizeV((0f, bl.S.Metrics.ButtonHeight))
                                .TextColorV(bl.S.Palette.Text)
                                .TextV(props.GameDataDirectory);

                            Node(pathRow)
                                .Mutate(bl.S.ActiveButton)
                                .SizeWeightTypeV(SizeWeightType.Self)
                                .TextV("Open Folder")
                                .OnClickF(props.OpenGameDataFolder);
                        }

                        Node(folderSection)
                            .Mutate(bl.S.MutedText)
                            .SizeRelativeV((1f, 0f))
                            .SizeTextRelativeV((0f, 1f))
                            .TextWrapV(true)
                            .TextV("Requires CD-ROM v1.07 ACD.EXE, GLOBAL.BSA, and loose asset overrides from Steam or CD-ROM.");
                    }

                    Node(body, out var sourceSection)
                        .SizeRelativeV((1f, 0f))
                        .SizeInnerSumRelativeV((0f, 1f))
                        .InnerLayoutV(InnerLayout.VerticalList)
                        .InnerSpacingV(6f);
                    {
                        Node(sourceSection)
                            .Mutate(bl.S.MutedLabel)
                            .TextV("GET THE ELDER SCROLLS: ARENA");

                        Node(sourceSection, out var sourceRow)
                            .Mutate(bl.S.HorizontalList)
                            .InnerSpacingV(8f);
                        {
                            Node(sourceRow)
                                .Mutate(bl.S.Button)
                                .TextV("The Elder Scrolls: Arena on Steam (Free)")
                                .OnClickF(props.OpenSteam);
                        }
                    }

                    Node(body)
                        .SizeRelativeV((1f, 0f))
                        .SizeV((0f, bl.S.Metrics.Hairline))
                        .ColorV(bl.S.Palette.Border);

                    Node(body, out var footerRow)
                        .Mutate(bl.S.HorizontalRow)
                        .SizeV((0f, bl.S.Metrics.ButtonHeight))
                        .InnerSpacingV(8f);
                    {
                        Node(footerRow)
                            .Mutate(bl.S.MutedText)
                            .SizeWeightV(1f)
                            .SizeRelativeV((1f, 1f))
                            .TextF(() => props.GetStatus());

                        Node(footerRow)
                            .Mutate(bl.S.Button)
                            .SizeWeightTypeV(SizeWeightType.Self)
                            .TextV("Rescan")
                            .OnClickF(props.Rescan);

                        Node(footerRow)
                            .Mutate(bl.S.Button)
                            .SizeWeightTypeV(SizeWeightType.Self)
                            .TextV("Quit")
                            .OnClickF(props.Quit);
                    }
                }
            }
        }

        return backdrop;
    }
}
