# CS2 Tactical Execute

Visual-first prototype for a turn-based Counter-Strike execute.

The current priority is the official Inferno camera spike: use CS2 itself as the visual renderer, stage a Banana to B execute on `de_inferno`, and drive the turn layer through named callout nodes instead of visible tiles.

## Primary Track: Official Inferno Renderer

This track does not start with a Workshop map. It starts by loading Valve's shipped Inferno:

```text
map de_inferno
```

Then it uses console/config tooling to prove the visual slice:

- locked high-oblique tactical camera over Banana/B
- real Inferno lighting, scale, agents, weapons, and utility visuals
- callout-node data for `Lower Banana -> Logs/Car -> Banana Entry -> B Site`
- scripted beat aliases for execute, contact, trade, plant, and debrief
- no visible movement grid, heatmap, AP bands, or tile reveal

Primary files:

- `docs/official-inferno-spike.md`
- `data/inferno-banana-execute.json`
- `tools/generate-official-inferno-cfg.mjs`
- `official-inferno/cfg/cte_inferno_tactical_spike.cfg`
- `tools/install-official-inferno-cfg.ps1`

Generate and install the cfg:

```powershell
node .\tools\generate-official-inferno-cfg.mjs
.\tools\install-official-inferno-cfg.ps1 -WhatIf
.\tools\install-official-inferno-cfg.ps1
```

In CS2:

```text
map de_inferno
exec cte_inferno_tactical_spike
cte_view
```

The cfg now includes seeded camera presets. If a preset needs refinement, use `cte_capture_mode` and `cte_capture_camera`.

## Target Look

Primary visual reference:

![2.5D director visual target](docs/reference/visual-target-2_5d-director.png)

- Fixed high-angle 2.5D camera from the T/Banana side toward B site.
- Real CS2 space, player silhouettes, smoke, cover, warm Inferno lighting.
- No grid, no minimap-style board, no debug overlays.
- Minimal diegetic annotation only: callout labels, one route arrow, contact lane pulse, actor glow.
- The reference must look like a camera-dressed 3D scene. A flat SVG/floorplan is not an acceptable visual target.

## Secondary Track: Workshop Slice

The existing Workshop scaffold is still kept as Track B. Use it only if the official-map proof shows the visual direction is worth deeper implementation but the interaction/overlay layer needs custom map control.

## Project Layout

- `data/inferno-banana-execute.json` defines the official Inferno callout-node scenario.
- `official-inferno/cfg/cte_inferno_tactical_spike.cfg` is the generated official-map console cfg.
- `docs/official-inferno-spike.md` defines the Path A spike workflow.
- `addon/content/csgo_addons/cs2_tactical_execute/` mirrors authored Workshop content for Track B.
- `addon/game/csgo_addons/cs2_tactical_execute/` mirrors runtime addon files for Track B.
- `docs/visual-direction.md` defines the visual target.
- `docs/reference/visual-target-2_5d-director.png` is the primary look reference.
- `docs/reference/visual-target-prompt.md` captures the bitmap concept prompt for the actual intended look.
- `addon/content/csgo_addons/cs2_tactical_execute/maps/cte_banana_execute.hammer.md` is the Hammer build sheet.
- `addon/content/csgo_addons/cs2_tactical_execute/maps/cte_entity_manifest.json` lists required Hammer entity names.
- `addon/content/csgo_addons/cs2_tactical_execute/scripts/cte_visual_director.js` is the first point_script scaffold.

## First Official Inferno Goal

Capture a 10-second video or screenshot sequence from `de_inferno` where a CS player can read:

`Lower Banana -> Logs/Car -> Banana Entry -> B Site -> Coffins/Oranges/CT`

The screenshot should look like a premium CS tactical-board game using real Inferno visuals.

## First Hammer Goal

Create `cte_banana_execute.vmap` in Hammer, using the build sheet and entity manifest. The first acceptance artifact is a screenshot from `cte_camera_director_planning` where a CS player can read:

`Lower Banana -> Logs/Car -> Banana Entry -> B Site -> Coffins/Oranges/CT`

## Install To CS2 Addons

Generate the first Hammer-openable visual map scaffold:

```powershell
node .\tools\generate-visual-vmap.mjs
```

After reviewing the files, mirror the addon scaffold into the CS2 install:

```powershell
.\tools\install-addon.ps1
```

Use `-WhatIf` first if you want to preview copied paths:

```powershell
.\tools\install-addon.ps1 -WhatIf
```

Launch CS2 Workshop Tools:

```powershell
.\tools\open-workshop-tools.ps1
```

Then open addon `cs2_tactical_execute` and map `maps/cte_banana_execute.vmap`.
