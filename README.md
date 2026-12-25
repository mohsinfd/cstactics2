# Phoenix Breach Study

A private Phoenix Point mod study for staged operator orders and coordinated native movement.

**Foundation not selected.** The owner requires original generated maps matching the approved references, the intended shared-timeline gameplay, and operator visuals before choosing a base mod. Custom-map verification takes priority. The 2026-11-08 source/public-example audit found no verified working original playable-map example; importing rendering meshes and selecting stock scenes do not prove that workflow. Maps and operators remain unverified; gameplay has partial evidence. See [the evidence and acceptance record](verification/foundation-audit-2026-11-08.json). No game was started and no installed files were changed for this audit.

**Current evidence:** the consolidated mod compiles and 45 standalone planning/lifecycle tests pass. Filesystem installation is recorded in `installation-status.json`; this consolidated build has not been enabled or run. An earlier, separate probe observed Sophia and Jacob moving concurrently for 90 frames with native movement-point costs; it did not provoke enemy overwatch.

## Working constraint

Continue through source files, compilation, and standalone tests. Do not launch the game, manipulate its process, automate its UI, or deploy into the game without a new explicit user instruction. The build script only writes inside this project.

## Build without the game running

Requirements: .NET SDK 10 and a locally installed Phoenix Point with its official ModSDK. Unity Editor and the Workshop GUI are not required for this code build.

```powershell
pwsh -NoProfile -File .\build.ps1
```

For a different installation location:

```powershell
pwsh -NoProfile -File .\build.ps1 -PhoenixPointDir 'D:\SteamLibrary\steamapps\common\Phoenix Point'
```

The build restores the .NET Framework reference pack if necessary, runs standalone tests, compiles the mod, and writes `dist/` and `artifacts/PhoenixBreach-0.1.0-preview.zip`. It does not install, launch, or control Phoenix Point.

## Prepared player interaction

These controls are implemented but await a manual game check:

- Select an available operator using the normal game controls.
- Hover an empty ground destination and press **F6** to stage a move. Repeating this for an operator replaces that operator's draft.
- Select other operators and stage up to five moves. Drafting spends no movement points.
- **F7** or **Together (test)** submits the batch after every route is revalidated. This experiment is disabled by default. Only a later controlled manual test should enable `EnableConcurrentMovementExperiment` in the main-menu Mod Settings.
- **In sequence** executes the prepared moves one after another, revalidating each delayed move.
- **F8** removes the selected operator's draft. **Clear draft** removes uncommitted moves.
- Native costs and already-started actions are never refunded. **Reset fault** is available only after native actions are idle.

Tutorials are deliberately excluded. The preview preserves native input waiting, prompt restrictions and movement validation. Its HUD uses a separate Unity UI canvas with a raycaster; click-through and keyboard-binding compatibility remain manual checks.

## Explicit limits

- This is coordination within Phoenix Point's existing player turn. Opposing factions do not yet execute on a new shared clock.
- Concurrent movement is disabled by default, so normal preview use does not query hidden overwatch to choose execution mode. In the explicitly enabled experiment, concurrent batches are refused when any native overwatch status is already armed. This conservative diagnostic guard examines engine state, including hidden actors, and is unsuitable for a fair shipping game. It does not establish correct reactions when circumstances change during a batch.
- A FIFO of later actor checks would evaluate later positions and could miss a genuine earlier exposure. No such queue is presented as a solved reaction system.
- No custom uniforms, weapons, animation or maps have been imported. The approved grounded modern visual references remain the target.
- No economy, bomb objective, 5v5 enemy planner, custom save state or production art pipeline is implemented here.
- Passing standalone tests establishes policy behavior for ordered inputs, not deterministic Phoenix Point combat, runtime integration, visual quality or whole-round playability.

## Manual runtime checkpoint (later, user-controlled)

When requested by the user, test in a disposable ordinary tactical mission with the official mod loader. The loader expects the two files from `dist/` inside a local mod directory such as `<Phoenix Point>/Mods/PhoenixBreachStudy/`; select Phoenix Point's mod-enabled launch mode and enable this mod. Disable the earlier feasibility probes to avoid overlapping controls. No installation is performed by this project.

Verify: stage two legal moves without spending points; replace/cancel drafts; make the second route invalid and confirm neither starts; execute two moves and confirm actual overlap, costs, native input blocking and return to selection; execute in sequence; check prompt, death, interruption, scene-end and disable cleanup. Compare against the game without this mod.

Armed-overwatch concurrency is a separate gate: both movers must cross a defended lane, the correct exposure must provoke an actual shot, and death/interruption must settle without losing the other actor. The current guard must not be relaxed merely to make that test appear to pass.

## Source and reuse

The game remains installed separately. No game assemblies, meshes, textures, animation clips, audio or maps are included in the output. Installed SDK assemblies are referenced read-only and marked not to copy. This is a Phoenix Point mod requiring the base game, not a standalone distribution of its engine.

Primary references: [official mod toolkit](https://github.com/SnapshotGames/PPWorkshopTool), [TFTV tactical hooks](https://github.com/Voland163/TFTV), [community ContentTool art recipes](https://github.com/UberMorgott/PhoenixPoint-Mod-ContentTool). ContentTool has separate noncommercial licensing and experimental whole-body/map limitations; it is not a project dependency.


