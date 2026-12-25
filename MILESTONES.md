# CS2 Tactical Execute Milestones

## Current Status

The repo is now pointed at **V0: Inferno Banana Execute**.

Done in this branch:

- Created the new working branch: `codex/cs2-tactical-execute`.
- Reauthored the scenario as `inferno_banana_execute_v0`.
- Added the V0 Inferno callouts: Lower Banana, Logs, Car, Sandbags, Banana Entry, B Site, Coffins, Oranges, CT, Ruins.
- Replaced player-facing AP/tile language with Plan Beat, Resolve Beat, Contact Freeze, callouts, and order slots.
- Added one-way authored LOS lanes so held angles behave like CS timing rather than a symmetric board game.
- Kept CTs scripted: Coffins Hold, Site Anchor, Rotator.
- Made `Plant B` carry the bomb through the route and resolve contact on the way instead of requiring a hidden movement order.
- Added `Continue` and `Fall Back Car` contact choices.
- Added WebAudio cues for UI confirmation, utility, contact, rifle shots, hits, plant, and round result.
- Updated the browser prototype to use the CS action language and smaller tactical-director overlays.
- Added tests for the recommended execute and the unflashed Entry death/trade-window branch.

## V0 Playable Loop

Goal:

Make one CS player understand and retry the scenario in under five minutes.

Current loop:

1. Briefing: `Inferno: Banana Execute`
2. Plan Beat: choose or queue CS-labeled orders
3. Resolve Beat: utility, route, contact, shots, plant timing
4. Contact Freeze: show the held lane and relevant decisions only
5. Debrief: success/failure, first contact, trade, bomb state, units down
6. Retry immediately

## V0 Scope

In:

- 3 Ts vs 3 scripted CTs
- Smoke CT
- Flash Coffins
- Swing Banana
- Contact Freeze
- Trade Coffins
- Clear Oranges
- Plant B
- Fall Back Car
- Retry

Out:

- Full Inferno
- Real AI
- Economy
- Multiplayer
- Full weapon set
- Free camera
- Tile grid
- Debug overlays

## Verification

Use:

```powershell
dotnet test
dotnet run --project game/Tools -- validate game/Scenarios/banana_execute_3v3.yaml
dotnet run --project game/Tools -- replay game/Scenarios/banana_execute_3v3.yaml
dotnet run --project game/Client --urls http://localhost:5177
```

Success means:

- The recommended execute plants.
- Swinging without flashing Coffins creates a lethal first contact and a trade option.
- The browser shows no AP/tile language in the primary UI.
- Contact reveals only the relevant held lane and decisions.

## Next Scenarios

Phase 1: Inferno

- Banana Execute
- B Retake
- A Pit Hold
- Mid to A Split
- Post-plant B

Phase 2: Mirage

- A Execute
- B Apps Pop
- Mid Control
- A Retake

Phase 3: Dust2

- Long Take
- Cat Split
- B Tunnels Pop
- A Retake
