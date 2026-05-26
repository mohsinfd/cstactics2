# Tactica2 Milestones

## Current Status

The repo is at **Milestone 3: First Human Playtest Prep**.

What is done:

- Empty repo was scaffolded into a .NET solution.
- `game/Sim` contains a Unity-free tactical sim core.
- `game/Scenarios/banana_execute_3v3.yaml` defines the first authored scenario.
- `game/Tools` can validate and replay a scenario from the command line.
- `game/Tools` can run an interactive terminal play loop for Banana Execute.
- `game/Client` serves a local browser prototype backed by the same sim.
- `game/Tests` has golden tests for the Banana Execute event sequence.
- The current replay proves the core product beat:
  `smoke -> swing -> contact -> reaction kill -> trade available -> flash -> trade -> plant -> round end`.
- The current play loop exposes legal scenario-specific actions, Planning/Executing/ContactDecision/Debrief phases, recommended-action selection, and a readable debrief.
- The browser prototype shows an authored Banana/B-site board image, unit miniatures, select-and-commit actions, a small Plan Queue, Run Execute playback, consequence previews, event playback, contact lane freeze, premium CONTACT beat, contact panel, key-beat feed, and debrief.
- Recommended Plan now queues: `Smoke CT -> Swing Banana -> Flash Oranges -> Trade Coffins -> Plant Path -> Plant B`.
- Playtest logging is exposed through `window.__TACTICA2_GET_PLAYTEST_LOG__()` and mirrors to browser local storage under `tactica2.playtestLog`.

How to see it today:

```powershell
dotnet test
dotnet run --project game/Tools -- replay game/Scenarios/banana_execute_3v3.yaml
dotnet run --project game/Tools -- play game/Scenarios/banana_execute_3v3.yaml
dotnet run --project game/Client --urls http://localhost:5177
```

This is now locally inspectable on this machine at `http://localhost:5177`. It is close to a first controlled friend test, but still needs stronger animation/audio polish and more meaningful failure branches before judging the final game feel.

## Milestone 1: Console Playtest Loop

Goal: make Banana Execute playable by one local developer in the terminal.

Status: **Done**

- Let a player choose from scenario-specific actions instead of always running the recommended plan.
- Add legal-action generation for each phase.
- Add explicit phase events for planning, executing, contact decision, and debrief.
- Print a readable debrief: who died, why, whether the bomb was planted, and what the key mistake/opportunity was.

Exit criteria:

- A developer can play Banana Execute locally without editing YAML.
- `dotnet test` passes.
- The recommended plan still passes the golden replay.

## Milestone 2: Visual Local Prototype

Goal: make the first visible board that feels like a tactical scenario, not a debug sim.

Status: **Done for this prototype pass**

- Fixed board view for Banana Execute.
- Simple unit markers for T and CT.
- Planning overlay: scenario action deck, select-and-commit flow, default/hover previews, current-beat callout, and board state.
- Execution overlay discipline: hide debug data, play recent sim events as a sequence, and show player-facing events.
- Contact freeze: show shooter lane, victim, and available trade call in the contact panel.
- Debrief panel: result, key contact, retry.

Exit criteria:

- One person can understand the scenario without reading the code.
- The visual prototype consumes sim events rather than duplicating gameplay logic.

## Milestone 3: First Human Playtest

Goal: put **Banana Execute 0.1** in front of friends.

Required:

- Start screen: `BANANA EXECUTE`. **Done**
- Buttons: `Start`, `Recommended Plan`, `Retry`. **Done**
- Playable loop: plan, run timing, freeze on contact, trade/plant/fail, debrief. **Done**
- No debug controls visible by default. **Mostly done**
- At least one clean local build path: Unity desktop, Unity WebGL, or browser prototype. **Browser prototype done**
- A short playtest log format for recording confusion, failures, and retries. **Done**

Exit criteria:

- A friend can play without a Discord explanation.
- The first run takes under 5 minutes.
- The player can retry immediately after failure.
- You can capture whether they understood: contact, trade, plant, and why they won/lost.

## Estimated Path To Human Playtest

Fastest practical route from the current repo:

- **Now** for local inspection and iteration.
- **Not yet** for a meaningful human playtest.
- **Next** to make the browser playtest shareable beyond localhost.
- **2-3 weeks** for a more polished Banana Execute 0.1 if we add stronger animations, audio, and playtest logging.

The biggest schedule decision is the client:

- Browser prototype is fastest to share by link.
- Unity is better for the real production path, but Unity is not installed on this machine yet.

Default recommendation:

Make the browser prototype shareable next, then run the first friend test before expanding to another scenario.
