# Game Repository Instructions

Before designing or editing in this repository, read:

1. This repository's `README.md`, relevant project and source files, and every
   applicable local `AGENTS.md` from the root to each target directory.
2. `../AlvorKit/docs/GameRepositoryInstructions.md`.
3. Every topic policy routed by that shared game guide for the intended paths
   and operation. Read `../AlvorKit/AGENTS.md` and applicable scoped AlvorKit
   instructions before designing a solution that changes AlvorKit.

Repeat the preflight if the solution scope expands. Do not assume another
sibling game repository exists.

## Local Overrides

- Use `src/` for the game, `lib/` for independently consumable pure-C# format and audio libraries (`ArenaRE.Data`, `ArenaRE.Audio`), and `scripts/` for the development launcher (`ArenaRE.Dev`), asset inspector (`ArenaRE.Inspect`), and audio verifier (`ArenaRE.AudioVerify`).
- Scope hierarchy is **`App -> World -> Level`** (`AppScope` / `AppLoaderScope`, `WorldScope` / `WorldLoaderScope`, `LevelScope` / `LevelLoaderScope`). Scope identity lives in `Layer/Scope/`, Vulkan resource owners (`AppVk`, `WorldVk`, `LevelVk`) and symmetric loaders/unloaders live in `Layer/`.
- Keep pure install discovery, user paths, settings, and loaded `ExeDataCatalog` + `ArenaArchive` identity in `ArenaRE.App`; shared Vulkan 1.3 indexed presentation (`AppVulkanPresenter`), `ClassicFramebuffer`, FLIC/font/graphic caches, controls, and audio in `ArenaRE.App.Frontend`; pure world rules, `ArenaRng`, calendar, player, geography, quests, text macros, shops, and DOS/native save codecs in `ArenaRE.World`; pure AlvorKit ECS (`LevelEntArena`, `ILevelComponents`), voxel dungeon/city grids, combat, spells, and AI in `ArenaRE.Level`; Classic `320x200` software 3D rendering, HUD, and future Modern Vulkan 3D rendering in `ArenaRE.Level.Frontend`; and states/lifecycle/classic menus in `ArenaRE.Menus`.
- Preserve faithful CD-ROM v1.07 (`ACD.EXE`) behavior in Classic mode while keeping `Level` simulation cleanly separated from `Level.Frontend` presentation so Modern 3D rendering can slot alongside Classic later.
- Create inspectable game lifetimes through `InjectorScopeGraph` with symmetric `*Loader` / `*FrontendLoader` and `*FrontendUnloader` / `*Unloader` runs. End active level, world, and app scopes cleanly on transition and exit.
- Keep the development (`scripts/ArenaRE.Dev`) and release (`src/ArenaRE`) clients on the same `RootLoadState` boot path. Attach `BridgeSetup` and `AlvorKit.Bridge.Generator` in `ArenaRE.Dev`.
- Never commit copyrighted Elder Scrolls: Arena binaries (`ACD.EXE`), archives (`GLOBAL.BSA`), data assets, text tables, or save files. Unpack `ACD.EXE` at runtime from the user's legal installation into typed `ExeDataCatalog` structures.
- Use `Ent` / `Ents` for all repository-owned prose, types, and identifiers per AlvorKit rules.
