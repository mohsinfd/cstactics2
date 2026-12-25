# Design intent and acceptance

The intended game uses grounded original modern operators and environments. Decision time is frozen. The player can revise one operator's orders or link available operators into an execute. Advancing time advances both factions and all committed activity together. Enemies react only to perceived sight and sound, not private drafts or whether the player selected one unit or a group.

The current code is an engine-feasibility slice, not acceptance of Phoenix Point's faction-turn design as the final design. No existing Gauntlet rules or presentation were imported.

## Foundation selection is on hold

The owner requires all three gates before finalizing the base mod. Verify custom map authoring first; hold further gameplay expansion while that route remains unverified.

- **Maps:** a repeatable original street/building authoring and import workflow; at least two generated layouts from the same original module kit; visible geometry agrees with navigation, cover, sight and projectile collision; objectives, scene transitions and save/reload work. Actual presentation must match the approved references to the owner's satisfaction.
- **Gameplay:** individual and coordinated execution on one opposing timeline, correct hostile reactions and exposure, earned information, interruption and deliberate readable pauses. Earlier two-actor movement overlap is only partial evidence.
- **Operators:** original grounded uniforms/gear at the accepted silhouette and material quality, with complete tactical action/deformation coverage, equipment changes and save/reload.

The source/public-example audit on 2026-11-08 verified no working original playable-map example. Stock scene generation and content-import recipes do not establish this pipeline. Both maps and operators remain unverified; gameplay has partial evidence. Full findings and primary sources are in `verification/foundation-audit-2026-11-08.json`. No game was started for that audit.

## Current acceptance slice

Stage native movement orders for up to five operators without spending points; validate the entire batch; execute concurrent orders or a conservative sequence; preserve native action costs, input waiting and lifecycle cleanup. Reject unavailable actors and invalid routes before starting. Record native outcomes without pretending interrupted actions arrived.

## Required later gates

1. Manually validate this consolidated adapter inside an ordinary tactical mission. Prior separate movement-probe footage does not certify this build.
2. Resolve and verify simultaneous reaction exposure: both movers crossing a held lane, each eligible exposure checked at the correct position, actual projectiles, death/interruption, no skipped actor or stale input lock.
3. Establish enemy decision-making on the shared timeline without resetting reaction readiness or revealing hidden information.
4. Establish original model/material/animation and playable-map replacement in the actual runtime before promising the approved visual target.
5. Judge one readable complete encounter before expanding economy, multiple maps or campaign systems.

A compile, a test count, a sprite render or an offline animation cannot substitute for player acceptance of gameplay and presentation.
