# Visual Direction: 2.5D Director View

Primary implementation path: prove this view first on official `de_inferno`. The Workshop-authored slice is now a secondary path if the official-map camera proof is strong but custom interaction/overlay control becomes necessary.

Primary reference image:

![2.5D director visual target](reference/visual-target-2_5d-director.png)

## North Star

The view should feel like Counter-Strike observed from above, but composed like an isometric tactics game. The player is watching a real execute frozen into tactical beats, not moving pieces on a board.

The primary target is `docs/reference/visual-target-2_5d-director.png`. The flat SVG reference is only a **layout diagram**. It is not final art and not an acceptable proof of the visual look. The real target is camera-dressed 3D space with perspective, ground tiling, wall height, cover volumes, smoke, actor silhouettes, shadows, and subtle world-space tactical marks.

## Camera

- Name: `cte_camera_director_planning`
- Type: fixed high-angle director camera.
- Position intent: high over Lower Banana, looking into B Site.
- Composition: keep the full execute path readable in one shot.
- FOV: narrow, about `38-45`, to compress space and reduce normal spectator-camera distortion.
- Movement: locked during planning; small scripted push only for contact or plant later.
- Rotation: no player-controlled camera in V0.

Recommended initial camera blockout:

```text
position: -640 -1120 860
look_at:    120   -40  88
fov: 40
```

Treat those numbers as the first Hammer pass, then adjust by screenshot.

## Environment

Build a recognizable, camera-dressed Inferno-inspired Banana/B slice:

- Warm plaster and stone walls.
- Cobblestone/brick ground.
- Narrow Banana corridor with a slight bend.
- B entrance choke.
- Coffins/New Box silhouette on the left/back of site.
- Oranges/New Box cover on the right side of site.
- CT/Ruins rotation lane in the back.
- Enough vertical cover height that players disappear/reappear around angles.

Do not build full Inferno for V0. Dress only what the director camera sees.

The camera-facing scene needs these visible visual layers:

- Cobblestone or brick tiling on the ground plane, with perspective compression.
- Tall plaster/stone walls that prove this is a real 3D CS2 space.
- Recognizable cover silhouettes for Coffins, Oranges, CT, and Car/Logs.
- Warm daylight, soft shadows, and readable contrast between actors and cover.
- Smoke and flash volumes that occupy the world, not abstract markers.
- T/CT actor silhouettes placed at believable combat heights.

## Visual Language

- T actors: blue/cyan glow only when selected or resolving.
- CT actors: red glow only on contact or when a held lane is revealed.
- Route: one amber world-space arrow, never multiple route options at once.
- Held lane: one thin red lane pulse during contact.
- Utility: smoke bloom at CT lane, flash pulse at Coffins.
- Labels: small, world-space, callout-only text.

## What To Avoid

- No visible tile grid.
- No heatmap.
- No AP bands.
- No debug text.
- No giant floating strategy UI.
- No free camera.
- No flat top-down map-table framing.

## Screenshot Acceptance

The first screenshot passes when:

- A CS player recognizes the space as Banana into B.
- T/CT positions are readable without labels.
- Coffins/Oranges/CT lanes are readable from cover placement.
- The camera feels tactical but still like a real CS2 map.
- The image has visible ground tiling, verticality, shadows, and prop/cover silhouettes.

The first screenshot fails if it reads as a top-down floorplan with an arrow, even if the route is correct. The Hammer screenshot must look closer to the bitmap concept target than to the SVG layout diagram.
