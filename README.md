# CS2 Tactical Execute

Turn-based Counter-Strike execute gameplay: call the strat, throw utility, swing
the held angle, freeze on contact, trade, plant, retry.

This branch keeps the existing local .NET/browser harness, but the gameplay layer
has been reframed around CS tactical beats instead of AP, tiles, or a generic
tactics board. The intended production target remains a CS2 Workshop experience
using CS2 map identity, utility language, weapon pressure, bombsites, and sounds.

## Current Slice

- Scenario: `inferno_banana_execute_v0`
- Map space: Inferno Banana/B slice
- Player side: T only, 3 Ts vs 3 scripted CTs
- Loop: Briefing -> Plan Beat -> Resolve Beat -> Contact Freeze -> Trade/Clear/Plant -> Debrief -> Retry
- Hero moment: crossing Coffins creates a contact freeze with Take Trade, Flash, Fall Back, Continue, or plant pressure depending on the state
- Recommended Execute: `Smoke CT -> Flash Coffins -> Swing Banana -> Trade Coffins -> Clear Oranges -> Plant B`
- Failure branch covered: swinging Banana without flashing Coffins drops Entry but keeps the trade window open

## Guardrails

- No visible tile grid.
- No AP in player-facing output.
- No XCOM framing.
- Use named CS callouts as positions.
- Player-facing actions use CS verbs: `Smoke CT`, `Flash Coffins`, `Swing Banana`, `Trade Coffins`, `Clear Oranges`, `Plant B`.
- During resolution, planning overlays hide and only timing, route, utility, and contact cues remain.

## Projects

- `game/Sim`: pure C# tactical-beat sim and scenario loader
- `game/Client`: local browser prototype backed by the sim
- `game/Tools`: scenario validator, replay dumper, and terminal play loop
- `game/Tests`: golden and play-session tests for Banana Execute

## Commands

```powershell
dotnet test
dotnet run --project game/Tools -- validate game/Scenarios/banana_execute_3v3.yaml
dotnet run --project game/Tools -- replay game/Scenarios/banana_execute_3v3.yaml
dotnet run --project game/Tools -- play game/Scenarios/banana_execute_3v3.yaml
dotnet run --project game/Tools -- play game/Scenarios/banana_execute_3v3.yaml --recommended
dotnet run --project game/Client --urls http://localhost:5177
```
