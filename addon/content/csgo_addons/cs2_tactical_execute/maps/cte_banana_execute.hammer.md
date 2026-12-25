# Hammer Build Sheet: cte_banana_execute

This is the visual implementation sheet for the first CS2 Workshop slice. Build the `.vmap` in Hammer; do not hand-edit the binary map file.

## Addon And Map

- Addon: `cs2_tactical_execute`
- Map: `cte_banana_execute`
- Controller entity: `cte_controller`
- Main camera: `cte_camera_director_planning`
- Visual target: use `docs/reference/visual-target-2_5d-director.png` as the art-direction reference. The SVG reference is layout-only.

This repo can generate a first-pass Hammer-openable `.vmap` with blockout masses:

```powershell
node .\tools\generate-visual-vmap.mjs
```

Treat the generated `.vmap` as a starting scaffold, not final art. In Hammer, replace dev-tinted blockout surfaces with real CS2 materials and props until the screenshot matches the PNG target.

## Blockout Scale

Use these coordinates as the first pass. Adjust only after checking the director camera screenshot.

```text
Lower Banana   0   -900   64
Logs        -140   -660   64
Car          150   -570   64
Sandbags      70   -300   64
Banana Entry  80    -40   64
B Site       220    280   64
Coffins     -120    320   64
Oranges      370    300   64
CT           280    610   64
Ruins        -70    610   64
```

## Geometry Pass

- Banana is a narrow, slightly curved corridor from `Lower Banana` to `Banana Entry`.
- B Site opens wider than Banana but stays compact from the camera.
- Keep cover heights around player chest/head height:
  - half walls: `72-96` units
  - tall cover: `128-176` units
  - site walls/buildings: `224-320` units
- Make silhouettes first, decoration second:
  - Coffins/New Box shape must be obvious from the camera.
  - Oranges side cover must make a right-side anchor readable.
  - CT lane must read as a back-site threat.
- Add visible floor tiling during the first pass. The scene should not read as a smooth top-down board.
- Use wall and cover height aggressively enough that the camera sees vertical faces, not only floor polygons.
- Place shadow-casting cover early. Shadows are part of the visual read, not polish.

## Materials And Props

Use CS2 stock assets and materials. Search the Asset Browser by visual category instead of relying on exact asset paths:

- `plaster`, `stucco`, `stone`, `cobble`, `brick`, `terracotta`
- `crate`, `barrel`, `sandbag`, `fountain`, `box`, `cart`
- Inferno skybox/backdrop assets are available in the local install under shipped Inferno map packages/prefabs.

Do not import custom art for V0 unless the stock assets cannot sell the shape.

Visual priority order:

1. Tiled/cobblestone ground.
2. Warm plaster/stone walls with visible vertical faces.
3. Coffins/Oranges/CT/Car cover silhouettes.
4. Player silhouettes and readable team color pulses.
5. Smoke/flash/tracer effects.
6. Small callout labels and route/contact helpers.

## Lighting

- Warm daylight with a clear sun direction from camera-left/front.
- Soft fill so CT silhouettes are readable under cover.
- Avoid deep black corners in Coffins/Oranges.
- Prefer a golden Inferno feel over neutral greybox lighting.

## Main Director Camera

Create a camera entity named `cte_camera_director_planning`.

First pass:

```text
position: -640 -1120 860
look target: cte_camera_target_site at 120 -40 88
fov: 40
```

Frame these in one shot:

```text
Lower Banana -> Logs/Car -> Banana Entry -> B Site -> Coffins/Oranges/CT
```

If the shot feels too flat, lower the camera slightly. If it feels too much like normal spectator CS, raise it and narrow FOV.

## Actors For Visual Pass

Use real CS2 player pawns/bots for the final visual pass. For early composition, temporary `prop_dynamic` stand-ins are acceptable only until bot placement is working.

Actor home positions:

```text
Entry      Banana Entry approach
Support    Car / Logs trade angle
IGL/Bomb   Lower Banana / Logs
Coffins    Coffins cover
Anchor     Oranges cover
Rotator    CT lane
```

## Minimal Visual Helpers

Create these as disabled-by-default helper entities so the script can reveal them:

- `cte_label_lower_banana`
- `cte_label_logs`
- `cte_label_car`
- `cte_label_sandbags`
- `cte_label_banana_entry`
- `cte_label_b_site`
- `cte_label_coffins`
- `cte_label_oranges`
- `cte_label_ct`
- `cte_label_ruins`
- `cte_route_banana` for the single route arrow.
- `cte_lane_coffins_banana` for the red contact lane.
- `cte_lane_ct_site` for the CT-to-site lane.
- `cte_fx_smoke_ct` for CT smoke marker/effect.
- `cte_fx_flash_coffins` for Coffins flash marker/effect.

No debug entities should be visible in the first screenshot.

## Screenshot Checklist

- The locked camera reads as a 2.5D director view.
- The space is recognizable as Inferno-inspired Banana into B.
- T path and CT held angles are readable from world geometry.
- No grid, no heatmap, no debug text.
- The screenshot still feels like CS2, not a standalone tactics board.
- The screenshot looks like a 3D tactical shooter scene, not a diagram with a route painted on it.
- The screenshot is visually closer to `visual-target-2_5d-director.png` than to the SVG layout.
