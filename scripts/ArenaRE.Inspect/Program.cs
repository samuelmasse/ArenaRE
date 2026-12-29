namespace ArenaRE;

/// <summary>Headless verifier auditing ACD.EXE unpacking and 100% of GLOBAL.BSA + loose Arena assets.</summary>
public static class Program
{
    /// <summary>Entry point for the ArenaRE asset inspection CLI.</summary>
    public static int Main(string[] args) => CreateRootCommand().Parse(args).Invoke();

    private static RootCommand CreateRootCommand()
    {
        var root = new RootCommand("ArenaRE asset corpus auditor and MIF/INF/voxel inspector.");
        CreateBaseBuilder().BindCommand(root, RunFullAudit);

        AddSubcommand<MifNameInspectConfig>(
            root, "mif", "Print a human-readable summary of a .MIF dungeon or city map.", false, RunMifSummary);
        AddSubcommand<MifGridInspectConfig>(
            root, "mif-grid", "Render an ASCII slice of a .MIF level grid.", false, RunMifGrid);
        AddSubcommand<MifPathInspectConfig>(
            root, "mif-path", "Find a walkable tile path between two cells in a .MIF level.", false, RunMifPath);
        AddSubcommand<MifJsonInspectConfig>(
            root, "mif-json", "Emit a structured JSON summary of a .MIF map.", true, RunMifJson);
        AddSubcommand<InfJsonInspectConfig>(
            root, "inf-json", "Emit a structured JSON dump of an .INF descriptor.", true, RunInfJson);
        AddSubcommand<VoxelCellInspectConfig>(
            root, "voxel-cell", "Emit a decoded JSON dump of a single .MIF voxel cell.", true, RunVoxelCell);
        return root;
    }

    private static ConfigBuilder CreateBaseBuilder() =>
        new ConfigBuilder()
            .WithEnvPrefix("ARENARE")
            .Add<RootGameDataConfig>();

    private static void AddSubcommand<TConfig>(
        RootCommand root,
        string name,
        string description,
        bool quietJson,
        Func<ArenaArchive, TConfig, int> handler) where TConfig : class, new()
    {
        var command = new Command(name, description);
        CreateBaseBuilder()
            .Add<TConfig>()
            .BindCommand(command, config =>
            {
                if (!TryMountContext(config, quietJson, out _, out _, out var archive))
                    return 1;

                return handler(archive, config.Get<TConfig>());
            });
        root.Subcommands.Add(command);
    }

    private static int RunFullAudit(ConfigLoadResult config)
    {
        if (!TryMountContext(config, false, out var image, out var catalog, out var archive))
            return 1;

        var failures = AuditAllAssets(archive, catalog);
        PrintMenuDiagnostics(image, archive);
        AuditPhase3Catalog(catalog, archive);
        return failures == 0 ? 0 : 2;
    }

    private static int RunMifSummary(ArenaArchive archive, MifNameInspectConfig cfg)
    {
        if (string.IsNullOrWhiteSpace(cfg.MifName))
            return FailUsage("Usage: mif <mifName>");

        DumpMifSummary(archive, cfg.MifName);
        return 0;
    }

    private static int RunMifGrid(ArenaArchive archive, MifGridInspectConfig cfg)
    {
        if (string.IsNullOrWhiteSpace(cfg.MifName))
            return FailUsage("Usage: mif-grid <mif> <level> <x0> <y0> <x1> <y1>");

        if (cfg is not { Level: { } level, X0: { } x0, Y0: { } y0, X1: { } x1, Y1: { } y1 })
            return FailUsage("Usage: mif-grid <mif> <level> <x0> <y0> <x1> <y1>");

        DumpMifGrid(archive, cfg.MifName, level, x0, y0, x1, y1);
        return 0;
    }

    private static int RunMifPath(ArenaArchive archive, MifPathInspectConfig cfg)
    {
        if (string.IsNullOrWhiteSpace(cfg.MifName))
            return FailUsage("Usage: mif-path <mif> <level> <sx> <sy> <gx> <gy>");

        if (cfg is not { Level: { } level, StartX: { } sx, StartY: { } sy, GoalX: { } gx, GoalY: { } gy })
            return FailUsage("Usage: mif-path <mif> <level> <sx> <sy> <gx> <gy>");

        FindMifPath(archive, cfg.MifName, level, sx, sy, gx, gy);
        return 0;
    }

    private static int RunMifJson(ArenaArchive archive, MifJsonInspectConfig cfg)
    {
        if (string.IsNullOrWhiteSpace(cfg.MifName))
            return FailUsage("Usage: mif-json <mif> [--floor <n>]");

        return MifJsonInspector.DumpMifJson(archive, cfg.MifName, cfg.Floor);
    }

    private static int RunInfJson(ArenaArchive archive, InfJsonInspectConfig cfg)
    {
        if (string.IsNullOrWhiteSpace(cfg.InfName))
            return FailUsage("Usage: inf-json <inf>");

        return MifJsonInspector.DumpInfJson(archive, cfg.InfName);
    }

    private static int RunVoxelCell(ArenaArchive archive, VoxelCellInspectConfig cfg)
    {
        if (string.IsNullOrWhiteSpace(cfg.MifName))
            return FailUsage("Usage: voxel-cell <mif> <floor> <col> <row>");

        if (cfg is not { Floor: { } floor, Col: { } col, Row: { } row })
            return FailUsage("Usage: voxel-cell <mif> <floor> <col> <row>");

        return MifJsonInspector.DumpVoxelCellJson(archive, cfg.MifName, floor, col, row);
    }

    private static bool TryMountContext(
        ConfigLoadResult config,
        bool quietJson,
        [NotNullWhen(true)] out AcdImage? image,
        out ExeDataCatalog catalog,
        [NotNullWhen(true)] out ArenaArchive? archive)
    {
        image = null;
        catalog = default;
        archive = null;

        var gameData = config.Get<RootGameDataConfig>();

        if (!AppInstallation.TryResolve(gameData.GameData, new GameUserPaths("ArenaRE"), out var gameDir, out var error))
        {
            Console.Error.WriteLine(error);
            return false;
        }

        if (!quietJson)
            Console.WriteLine($"Game directory: {gameDir}");

        var exePath = ArenaArchive.FindFileCaseInsensitive(gameDir, "ACD.EXE");

        if (exePath == null)
        {
            Console.Error.WriteLine($"ACD.EXE not found in '{gameDir}'.");
            return false;
        }

        image = PkLiteUnpacker.LoadVerified(exePath);
        catalog = ExeDataExtractor.Extract(image);

        if (!quietJson)
            PrintCatalogSummary(image, catalog);

        archive = ArenaArchive.Mount(gameDir, catalog);

        if (!quietJson)
        {
            Console.WriteLine(
                $"Archive mounted: {archive.BsaEntryCount} BSA entries, {archive.LooseFileCount} loose files, "
                + $"{archive.Entries.Count} total.");
        }

        return true;
    }

    private static int FailUsage(string message)
    {
        Console.Error.WriteLine(message);
        return 2;
    }

    private static void AuditPhase3Catalog(ExeDataCatalog catalog, ArenaArchive archive)
    {
        Console.WriteLine();
        Console.WriteLine("=== Phase 3 Catalog & World Data Audit ===");
        var chars = catalog.Characters;
        Console.WriteLine($"  Classes ({chars.Classes.Count}): {string.Join(", ", chars.Classes.Select(c => $"{c.Name}(HD{c.HitDie},XP{c.BaseXp})"))}");
        Console.WriteLine($"  Races ({chars.Races.Count}): {string.Join(", ", chars.Races.Select(r => $"{r.Name}/{r.ProvinceName}"))}");
        Console.WriteLine(
            $"  Calendar: {catalog.Calendar.MonthNames.Count} months, {catalog.Calendar.WeekdayNames.Count} weekdays, "
            + $"{catalog.Calendar.HolidayDaysOfYear.Length} holidays");

        var classesDat = ClassesDat.Parse(archive.ReadAllBytes("CLASSES.DAT"));
        var questions = QuestionTxt.Parse(archive.ReadAllBytes("QUESTION.TXT"));
        var templates = TemplateDat.Parse(archive.ReadAllBytes("TEMPLATE.DAT"));
        var spells = SpellListDat.Parse(archive.ReadAllBytes("SPELLS.LST"));
        var sampleQuizClass = classesDat.ResolveClassId(10, 0, 0) & 0x1F;
        Console.WriteLine(
            $"  CLASSES.DAT: warrior10->class {sampleQuizClass} | QUESTION.TXT: {questions.Questions.Count} questions | "
            + $"TEMPLATE.DAT: {templates.EntryCount} entries | SPELLS.LST: {spells.Count} spells");
        Console.WriteLine($"  Vision #1400 len={templates.GetFirst(0x0578).Length} chars | Race0 bio #1409 len={templates.GetFirst(0x0581).Length} chars");

        var testBuf = new byte[DosSaveCodec.EncryptedGameStateBytes];
        testBuf[0x04] = 3;
        testBuf[0x09] = (byte)'A';
        var snap = new DosSaveSnapshot(
            0,
            "RoundTripTest",
            new(new byte[64000], new byte[768]),
            new(new ushort[128 * 128], new ushort[128 * 128], new ushort[128 * 128]),
            new(
                new byte[DosSaveCodec.EngineLevelStateBytes],
                testBuf,
                new byte[DosSaveCodec.CreatureBlockBytes],
                new byte[DosSaveCodec.FloorPileBlockBytes],
                new byte[DosSaveCodec.SpellTimerBlockBytes]),
            null);
        var (sg, se) = DosSaveCodec.WriteSlot(snap);
        var back = DosSaveCodec.ReadSlot(0, "RoundTripTest", sg, se);
        var ok = back.Blocks.DecryptedGameState[0x04] == 3 && back.Blocks.DecryptedGameState[0x09] == (byte)'A';
        Console.WriteLine($"  DosSaveCodec round-trip: {(ok ? "PASS" : "FAIL")} (SAVEGAME={sg.Length} B, SAVEENGN={se.Length} B)");
        var startInf = InfDescriptor.Parse(archive.ReadAllBytes("START.INF"));
        Console.WriteLine(
            $"  START.INF: floors={startInf.FloorTextures.Count} walls={startInf.WallTextures.Count} "
            + $"slots={startInf.TextureSlots.Count} ceilTex={startInf.Metadata.CeilingTextureId}");
    }

    private static void PrintMenuDiagnostics(AcdImage image, ArenaArchive archive)
    {
        Console.WriteLine();
        Console.WriteLine("=== Main Menu Region Raw Check ===");

        for (var i = 0; i < 3; i++)
        {
            var off = (ushort)(0x6300 + i * 0x62);
            var x = image.ReadU16(AcdImage.DataSegment, off);
            var y = image.ReadU16(AcdImage.DataSegment, (ushort)(off + 2));
            var w = image.ReadU16(AcdImage.DataSegment, (ushort)(off + 4));
            var h = image.ReadU16(AcdImage.DataSegment, (ushort)(off + 6));
            var key = image.ReadU8(AcdImage.DataSegment, (ushort)(off + 0x59));
            var handlerOff = image.ReadU16(AcdImage.DataSegment, (ushort)(off + 0x5E));
            var handlerSeg = image.ReadU16(AcdImage.DataSegment, (ushort)(off + 0x60));
            Console.WriteLine($"  Region[{i}] @DATA:{off:X4}: x={x} y={y} w={w} h={h} hotkey=0x{key:X2}('{((char)key)}') handler={handlerSeg:X4}:{handlerOff:X4}");
        }

        var dgroupLinear = AcdImage.LinearOffset(AcdImage.DgroupSegment, 0);
        var dgroup = image.Bytes[dgroupLinear..];
        var needle = "ARENARW"u8;
        var hit = dgroup.IndexOf(needle);
        Console.WriteLine($"  ARENARW in exe data: {(hit >= 0 ? $"0x{hit:X4} = '{image.ReadCString(AcdImage.DgroupSegment, (ushort)hit)}'" : "not found")}");

        var menuImg = ImgGraphic.Parse(archive.ReadAllBytes("MENU.IMG"));
        var titleImg = ImgGraphic.Parse(archive.ReadAllBytes("TITLE.IMG"));
        var quoteImg = ImgGraphic.Parse(archive.ReadAllBytes("QUOTE.IMG"));
        Console.WriteLine($"  MENU.IMG : {menuImg.Size.X}x{menuImg.Size.Y} offset={menuImg.Offset} flags=0x{menuImg.Flags:X4} hasPal={menuImg.Palette != null}");
        Console.WriteLine($"  TITLE.IMG: {titleImg.Size.X}x{titleImg.Size.Y} offset={titleImg.Offset} flags=0x{titleImg.Flags:X4} hasPal={titleImg.Palette != null}");
        Console.WriteLine($"  QUOTE.IMG: {quoteImg.Size.X}x{quoteImg.Size.Y} offset={quoteImg.Offset} flags=0x{quoteImg.Flags:X4} hasPal={quoteImg.Palette != null}");
    }

    private static void PrintCatalogSummary(AcdImage image, ExeDataCatalog catalog)
    {
        Console.WriteLine($"ACD.EXE verified: {image.Bytes.Length} B unpacked, {image.Relocations.Count} relocations, entry={image.InitCs:X4}:{image.InitIp:X4}");
        Console.WriteLine(
            $"BSA archive: {catalog.BsaArchiveName}, encrypted exts=[{string.Join(", ", catalog.BsaEncryption.EncryptedExtensions)}], "
            + $"xorKey={Convert.ToHexString(catalog.BsaEncryption.XorKey)}");
        var title = catalog.TitleSequence;
        Console.WriteLine($"Intro movie={title.IntroMovieName}, song={title.IntroSongName}, title={title.TitleImageName}, quote={title.QuoteImageName}");
        Console.WriteLine(
            $"Scroll movie={title.ScrollMovieName}, menu={title.MainMenuImageName}, "
            + $"storySong={title.OpeningStorySongName}, worldPal={title.WorldPaletteName}");
        Console.WriteLine(
            $"Intro slides ({title.IntroScrollSlides.Count}): "
            + $"{string.Join(", ", title.IntroScrollSlides.Select(s => $"{s.ImageName}({s.HoldRetraces})"))}");
        Console.WriteLine(
            $"Story slides ({title.OpeningStorySlides.Count}): "
            + $"{string.Join(", ", title.OpeningStorySlides.Select(s => $"{s.ImageName}({s.HoldRetraces})"))}");

        foreach (var region in title.MainMenuRegions)
            Console.WriteLine(
                $"MainMenu region: {region.Action} bounds=({region.Bounds.Min.X},{region.Bounds.Min.Y})-"
                + $"({region.Bounds.Max.X},{region.Bounds.Max.Y}) hotkey='{region.Hotkey}'");

        Console.WriteLine($"Discovered font DAT names ({catalog.FontNames.Count}): {string.Join(", ", catalog.FontNames)}");
    }

    private static int AuditAllAssets(ArenaArchive archive, ExeDataCatalog catalog)
    {
        var fontSet = new HashSet<string>(catalog.FontNames, StringComparer.OrdinalIgnoreCase);
        var stats = new Dictionary<string, AuditCounter>(StringComparer.OrdinalIgnoreCase);
        var failures = new List<string>();

        foreach (var entry in archive.Entries)
        {
            var ext = GetCategory(entry.Name, fontSet);

            if (!stats.TryGetValue(ext, out var counter))
            {
                counter = new();
                stats[ext] = counter;
            }

            if (TryAuditEntry(archive, entry, ext, out var error))
                counter.Passed++;
            else
            {
                counter.Failed++;
                failures.Add($"{entry.Name} ({entry.Size} B, loose={entry.IsLooseOverride}): {error}");
            }
        }

        Console.WriteLine();
        Console.WriteLine("=== Asset Audit Summary ===");

        foreach (var pair in stats.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
            Console.WriteLine($"  {pair.Key,-12}: {pair.Value.Passed,4} ok, {pair.Value.Failed,4} failed");

        if (failures.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine($"=== Failures ({failures.Count}) ===");

            foreach (var failure in failures.Take(60))
                Console.WriteLine($"  FAIL: {failure}");
        }

        return failures.Count;
    }

    private static string GetCategory(string name, HashSet<string> fontSet)
    {
        if (name.StartsWith("CITYDATA.", StringComparison.OrdinalIgnoreCase))
            return "CITYDATA";

        if (fontSet.Contains(name))
            return "FONT.DAT";

        var ext = Path.GetExtension(name);
        return string.IsNullOrEmpty(ext) ? "(none)" : ext.ToUpperInvariant();
    }

    private static bool TryAuditEntry(ArenaArchive archive, ArenaArchiveEntry entry, string category, out string error)
    {
        error = string.Empty;

        try
        {
            var bytes = archive.ReadAllBytes(entry.Name);

            switch (category)
            {
                case ".COL":
                    ArenaPalette.ParseCol(bytes);
                    return true;

                case ".LGT":
                    LightTable.Parse(bytes);
                    return true;

                case ".SET":
                    TextureSet.Parse(bytes);
                    return true;

                case ".IMG":
                    ImgGraphic.Parse(bytes);
                    return true;

                case ".CIF":
                    CifGraphic.Parse(bytes);
                    return true;

                case ".DFA":
                    DfaGraphic.Parse(bytes);
                    return true;

                case ".CFA":
                    CfaGraphic.Parse(bytes);
                    return true;

                case ".FLC":
                    AuditFlc(bytes);
                    return true;

                case "FONT.DAT":
                    ArenaFont.Parse(bytes);
                    return true;

                case ".MIF":
                    MifMap.Parse(bytes);
                    return true;

                case ".RMD":
                    RmdChunk.Parse(bytes);
                    return true;

                case ".INF":
                    InfDescriptor.Parse(bytes);
                    return true;

                case "CITYDATA":
                    CityDataTable.Parse(bytes);
                    return true;

                default:
                    return true;
            }
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static void DumpMifSummary(ArenaArchive archive, string mifName)
    {
        if (!archive.TryReadAllBytes(mifName, out var bytes))
        {
            Console.Error.WriteLine($"MIF '{mifName}' not found.");
            return;
        }

        var mif = MifMap.Parse(bytes);
        Console.WriteLine(
            $"=== {mifName}: {mif.GridSize.X}x{mif.GridSize.Y}, levels={mif.Levels.Count}, "
            + $"startLvl={mif.StartingLevelIndex}, starts={string.Join(",", mif.StartPoints)} ===");

        for (var l = 0; l < mif.Levels.Count; l++)
        {
            var lv = mif.Levels[l];
            InfDescriptor? inf = null;
            if (!string.IsNullOrEmpty(lv.InfoFileName) && archive.TryReadAllBytes(lv.InfoFileName, out var infBytes))
                inf = InfDescriptor.Parse(infBytes);

            Console.WriteLine(
                $"--- Level {l}: name='{lv.Name}' inf='{lv.InfoFileName}' locks={lv.Locks.Count} "
                + $"trigs={lv.Triggers.Count} textKeys={inf?.TextEntries.Count ?? 0} ---");
            if (lv.Locks.Count > 0)
                Console.WriteLine("  Locks: " + string.Join(", ", lv.Locks.Select(k => $"({k.X},{k.Y},lv={k.LockLevel})")));
            if (inf != null)
            {
                foreach (var kv in inf.TextEntries.OrderBy(k => k.Key))
                {
                    var flat = kv.Value.Replace("\r", " ").Replace("\n", " ");
                    if (flat.Contains('^') || kv.Key < 10)
                        Console.WriteLine($"  INF text[{kv.Key}]: {(flat.Contains('^') ? flat : flat[..Math.Min(110, flat.Length)])}");
                }
                Console.WriteLine(
                    $"  INF levelUpTex={inf.Metadata.LevelUpTextureId} levelDownTex={inf.Metadata.LevelDownTextureId} "
                    + $"items={string.Join(",", inf.ItemFlats.Select(kv => $"item{kv.Key}->0x{kv.Value:X2}"))}");
            }

            var itemFlatSet = inf != null ? inf.ItemFlats.Values.ToHashSet() : [];
            var upTex = inf?.Metadata.LevelUpTextureId ?? -1;
            var dnTex = inf?.Metadata.LevelDownTextureId ?? -1;
            int mw = mif.GridSize.X, mh = mif.GridSize.Y;
            var trans = new List<string>();
            var stairsUp = new List<(int C, int R)>();
            var stairsDn = new List<(int C, int R)>();
            var questItems = new List<(int C, int R, string Name)>();
            var specialFlats = new List<string>();
            var doors = new List<string>();
            var lavaCount = 0;
            var waterCount = 0;
            var qFlat = inf != null && inf.ItemFlats.TryGetValue(13, out var qf) ? qf : -1;

            for (var r = 0; r < mh; r++)
            {
                for (var c = 0; c < mw; c++)
                {
                    var w = lv.Walls[r * mw + c];
                    var f = lv.Floor[r * mw + c];
                    var fhi = f >> 8;
                    if (fhi == 0x0D || fhi == 0xED) waterCount++;
                    else if (fhi == 0x0E || fhi == 0xEE) lavaCount++;

                    var whi = w >> 12;
                    var wlo = w & 0xFF;
                    var wbyteHi = (w >> 8) & 0xFF;
                    if (upTex >= 0 && (wlo == upTex || wbyteHi == upTex) && whi != 0x8)
                        stairsUp.Add((c, r));
                    if (dnTex >= 0 && (wlo == dnTex || wbyteHi == dnTex) && whi != 0x8)
                        stairsDn.Add((c, r));
                    if (whi == 0xA)
                        trans.Add($"({c},{r}):0x{w:X4}");
                    else if (whi == 0xB)
                        doors.Add($"({c},{r}):0x{w:X4}");
                    else if (whi == 0x8)
                    {
                        var fid = w & 0xFF;
                        if (fid == qFlat)
                            questItems.Add((c, r, fid < inf!.Flats.Count ? inf.Flats[fid].AssetName : "?"));
                        if (itemFlatSet.Contains(fid))
                        {
                            var asset = inf != null && fid < inf.Flats.Count ? inf.Flats[fid].AssetName : "?";
                            specialFlats.Add($"({c},{r}):fid=0x{fid:X2}({asset})");
                        }
                    }
                }
            }

            Console.WriteLine(
                $"  Water={waterCount} Lava={lavaCount} Doors={doors.Count} "
                + $"StairsUp({stairsUp.Count}): {string.Join(" ", stairsUp.Take(10))} "
                + $"StairsDn({stairsDn.Count}): {string.Join(" ", stairsDn.Take(10))}");
            Console.WriteLine($"  QuestItems(item13): {string.Join(" ", questItems)} | Trans({trans.Count}): {string.Join(" ", trans.Take(16))}");
            Console.WriteLine($"  SpecialFlats({specialFlats.Count}): {string.Join(" ", specialFlats.Take(24))}");
            var trigList = lv.Triggers.Where(t => t.TextIndex != 0).Take(16).Select(t => $"({t.X},{t.Y},txt={t.TextIndex},snd={t.SoundIndex})");
            Console.WriteLine($"  TextTriggers: {string.Join(" ", trigList)}");
        }
    }

    private static void DumpMifGrid(ArenaArchive archive, string mifName, int levelIdx, int x0, int y0, int x1, int y1)
    {
        if (!archive.TryReadAllBytes(mifName, out var bytes))
        {
            Console.Error.WriteLine($"MIF '{mifName}' not found.");
            return;
        }
        var mif = MifMap.Parse(bytes);
        var lv = mif.Levels[levelIdx];
        InfDescriptor? inf = !string.IsNullOrEmpty(lv.InfoFileName) && archive.TryReadAllBytes(lv.InfoFileName, out var infB) ? InfDescriptor.Parse(infB) : null;
        int mw = mif.GridSize.X, mh = mif.GridSize.Y;
        var lockSet = lv.Locks.ToDictionary(k => (k.X, k.Y), k => k.LockLevel);
        x0 = Math.Clamp(x0, 0, mw - 1); x1 = Math.Clamp(x1, 0, mw - 1);
        y0 = Math.Clamp(y0, 0, mh - 1); y1 = Math.Clamp(y1, 0, mh - 1);
        Console.WriteLine($"=== {mifName} L{levelIdx} [{x0}..{x1}, {y0}..{y1}] ===");
        var raisedNotes = new List<string>();
        var flatNotes = new List<string>();
        for (var r = y0; r <= y1; r++)
        {
            Console.Write($"{r:D2}: ");
            for (var c = x0; c <= x1; c++)
            {
                var w = lv.Walls[r * mw + c];
                var f = lv.Floor[r * mw + c];
                var fhi = f >> 8;
                char ch;
                if (w == 0)
                    ch = fhi is 0x0D or 0xED ? '~' : fhi is 0x0E or 0xEE ? 'L' : fhi is 0x0C or 0xEC ? 'P' : '.';
                else if ((w >> 15) == 0)
                {
                    if ((w & 0xFF) == (w >> 8))
                        ch = '#';
                    else
                    {
                        ch = '^';
                        raisedNotes.Add($"({c},{r}):w=0x{w:X4},f=0x{f:X4}");
                    }
                }
                else
                {
                    var whi = w >> 12;
                    if (whi == 0x8)
                    {
                        var fid = w & 0xFF;
                        var fname = inf != null && fid < inf.Flats.Count ? inf.Flats[fid].AssetName : "?";
                        flatNotes.Add($"({c},{r}):0x{fid:X2}({fname})");
                    }
                    ch = whi switch
                    {
                        0x8 => '*',
                        0x9 => '/',
                        0xA => '=',
                        0xB => lockSet.ContainsKey((c, r)) ? 'X' : 'D',
                        0xC => 'C',
                        0xD => 'S',
                        _ => '?',
                    };
                }
                Console.Write(ch);
            }
            Console.WriteLine();
        }
        if (raisedNotes.Count > 0)
            Console.WriteLine($"Raised ({raisedNotes.Count}): " + string.Join(" ", raisedNotes.Take(80)));
        if (flatNotes.Count > 0)
            Console.WriteLine($"Flats ({flatNotes.Count}): " + string.Join(" ", flatNotes));
    }

    private static void FindMifPath(ArenaArchive archive, string mifName, int levelIdx, int sx, int sy, int gx, int gy)
    {
        if (!archive.TryReadAllBytes(mifName, out var bytes))
        {
            Console.Error.WriteLine($"MIF '{mifName}' not found.");
            return;
        }
        var mif = MifMap.Parse(bytes);
        var lv = mif.Levels[levelIdx];
        int mw = mif.GridSize.X, mh = mif.GridSize.Y;
        var lockSet = lv.Locks.ToDictionary(k => (k.X, k.Y), k => k.LockLevel);

        int TileTopHeight(int c, int r)
        {
            var w = lv.Walls[r * mw + c];
            if (w == 0) return 0;
            if ((w >> 15) == 0)
            {
                if ((w & 0xFF) == (w >> 8)) return -1; // solid wall
                int bot = ((w >> 8) & 0x07) * 8;
                int span = ((w >> 11) & 0x0F) * 8;
                return bot == 0 ? span : 0; // overhanging block with bottom > 0 can be walked under if bottom >= 60, else raised step
            }
            var whi = w >> 12;
            if (whi == 0x8) return 0; // flat
            if (whi == 0xB) return lockSet.ContainsKey((c, r)) ? -2 : 0; // door
            if (whi == 0xA) return 0; // transparent/fence/bridge? check
            return -1;
        }

        // Try 1: unlocked, max step-up <= 48; Try 2: allow locked doors (costly)
        foreach (var allowLocked in new[] { false, true })
        {
            var prev = new Dictionary<(int, int), (int, int)>();
            var dist = new Dictionary<(int, int), int> { [(sx, sy)] = 0 };
            var pq = new PriorityQueue<(int, int), int>();
            pq.Enqueue((sx, sy), 0);
            int[] dx = [1, -1, 0, 0], dy = [0, 0, 1, -1];
            bool found = false;
            while (pq.Count > 0)
            {
                var (cx, cy) = pq.Dequeue();
                if (cx == gx && cy == gy) { found = true; break; }
                var ch = TileTopHeight(cx, cy);
                var cd = dist[(cx, cy)];
                for (var d = 0; d < 4; d++)
                {
                    int nx = cx + dx[d], ny = cy + dy[d];
                    if (nx < 0 || nx >= mw || ny < 0 || ny >= mh) continue;
                    var nh = TileTopHeight(nx, ny);
                    if (nh == -1) continue;
                    if (nh == -2 && !allowLocked) continue;
                    int stepCost = 1;
                    if (nh == -2) stepCost = 1000;
                    else if (nh - Math.Max(0, ch) > 48) continue; // too high to step up without jumping/levitating
                    var fhi = lv.Floor[ny * mw + nx] >> 8;
                    if (fhi is 0x0D or 0xED) stepCost += 2;
                    if (fhi is 0x0E or 0xEE) stepCost += 50;
                    var nd = cd + stepCost;
                    if (!dist.TryGetValue((nx, ny), out var od) || nd < od)
                    {
                        dist[(nx, ny)] = nd;
                        prev[(nx, ny)] = (cx, cy);
                        pq.Enqueue((nx, ny), nd);
                    }
                }
            }
            Console.WriteLine($"Path (allowLocked={allowLocked}): found={found}");
            if (found)
            {
                var path = new List<(int x, int y)>();
                var cur = (gx, gy);
                while (cur != (sx, sy)) { path.Add(cur); cur = prev[cur]; }
                path.Add((sx, sy));
                path.Reverse();
                Console.WriteLine($"  Length={path.Count - 1} steps, cost={dist[(gx, gy)]}:");
                // Print waypoints (turns + special tiles)
                for (var i = 0; i < path.Count; i++)
                {
                    var (px, py) = path[i];
                    var w = lv.Walls[py * mw + px];
                    var fhi = lv.Floor[py * mw + px] >> 8;
                    bool turn = i == 0 || i == path.Count - 1 ||
                        (path[i].x - path[i - 1].x != path[i + 1].x - path[i].x || path[i].y - path[i - 1].y != path[i + 1].y - path[i].y);
                    string tag = "";
                    if ((w >> 12) == 0xB) tag = lockSet.TryGetValue((px, py), out var ll) ? $"[LOCKED lv={ll}]" : "[DOOR]";
                    else if (w != 0 && (w >> 15) == 0) tag = $"[RAISED 0x{w:X4} h={TileTopHeight(px, py)}]";
                    else if ((w >> 12) == 0x8) tag = $"[FLAT 0x{w & 0xFF:X2}]";
                    else if ((w >> 12) == 0xA) tag = $"[TRANS 0x{w:X4}]";
                    if (fhi is 0x0D or 0xED) tag += "[WATER]";
                    else if (fhi is 0x0E or 0xEE) tag += "[LAVA]";
                    if (turn || tag.Length > 0)
                        Console.WriteLine($"    [{i:D3}] ({px},{py}) {tag}");
                }
                break;
            }
        }
    }

    private static void AuditFlc(byte[] bytes)
    {
        var movie = FlcMovie.Parse(bytes);
        var decoder = new FlcDecoder(movie);

        while (decoder.DecodeNextFrame())
        {
        }
    }

    private class AuditCounter
    {
        public int Passed;
        public int Failed;
    }
}
