# Official Inferno Tactical Camera Spike

This is the primary visual-first track.

Use CS2 official Inferno as the renderer. Do not rebuild Inferno, do not show a grid, and do not try to make CS2 own the whole turn-based ruleset for V0.

## Goal

Prove this screenshot/video:

- official `de_inferno`
- locked high-oblique camera over Banana into B
- six staged T/CT actors
- one route cue
- one Coffins held-lane moment
- one CT smoke/plant moment

If that looks premium, the visual-quality problem is solved enough to justify a deeper implementation.

## What This Track Can Do With Config Only

The generated cfg can:

- load the official map
- set a practice-friendly server state
- hide the normal HUD/viewmodel
- provide camera aliases for planning/contact/plant beats
- print the callout-node graph, actors, lanes, and beat list
- snap to seeded `spec_goto` camera coordinates from shipped overview/annotation data
- help refine those coordinates if the first view needs tuning

The generated cfg cannot:

- inject custom world-space arrows into Valve's shipped map
- create clickable tactical UI
- persist custom entities on official Inferno
- run a full turn-based state machine inside `de_inferno`

Those need an external overlay, a server/plugin layer, or a later Workshop-authored map. The point of this spike is to prove the camera and real CS2 visual read first.

## Files

- `data/inferno-banana-execute.json` is the source of truth for callout nodes, lanes, actors, overlays, and beats.
- `tools/generate-official-inferno-cfg.mjs` generates the CS2 console cfg from that data.
- `official-inferno/cfg/cte_inferno_tactical_spike.cfg` is the generated cfg to install into CS2.
- `tools/install-official-inferno-cfg.ps1` copies the generated cfg into `game/csgo/cfg`.

## Quick Start

Generate the cfg:

```powershell
node .\tools\generate-official-inferno-cfg.mjs
```

Preview install:

```powershell
.\tools\install-official-inferno-cfg.ps1 -WhatIf
```

Install:

```powershell
.\tools\install-official-inferno-cfg.ps1
```

In CS2 console:

```text
map de_inferno
exec cte_inferno_tactical_spike
cte_view
```

## Camera Adjustment Loop

The scenario includes seeded camera coordinates. Only use this loop if the default view needs refinement.

1. Run `map de_inferno`.
2. Run `exec cte_inferno_tactical_spike`.
3. Run `cte_setup`.
4. Run `cte_capture_mode`.
5. Move to the high-oblique Banana to B composition.
6. Run `cte_capture_camera`.
7. Copy the printed `setpos_exact` and `setang` values into the matching `specGoto` object in `data/inferno-banana-execute.json`.
8. Regenerate the cfg.

Use the same loop for `planning`, `contact`, and `plant`.

## Data Shape For Captured Cameras

Camera presets use this shape:

```json
{
  "position": [0, 0, 0],
  "angles": [0, 0, 0],
  "fov": 54
}
```

`position` comes from `setpos_exact`. `angles` comes from `setang`.

## V0 Beat Flow

Use these aliases after staging the scene:

```text
cte_beat_start
cte_beat_execute
cte_beat_smoke
cte_beat_contact
cte_beat_trade
cte_beat_plant
cte_beat_debrief
```

Each beat currently switches camera state and prints the intended tactical moment. Once camera coordinates are captured, this becomes a fast screenshot/video storyboard on real Inferno.

## Success Check

The spike succeeds when a 10-second capture clearly reads as:

- Banana to B on real Inferno
- T entry/support/bomb roles staged in plausible positions
- CT Coffins/Oranges/CT threats staged in plausible positions
- tactical camera rather than radar-flat top-down
- no visible grid, heatmap, or debug board

The Workshop-authored map remains useful as Track B, but it is no longer the first proof of the visual direction.
