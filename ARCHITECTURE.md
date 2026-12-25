# Architecture

## Boundary

Phoenix Point owns tactical geometry, movement, animation, costs, targeting, projectiles, damage, ordinary faction turns and native reactions. This project adds a bounded draft/commit coordinator. It does not replace the authoritative battle simulation.

## Modules

- `src/Planning`: a pure .NET Standard 2.0 policy. It accepts immutable actor/destination drafts and talks to a generic move port. The native mod source-links these files into one DLL; tests reference the standalone library.
- `src/Mod/BreachMod.cs`: the C# mod entry point, native port, input checks, UI and observation-only projectile patch. It references the installed official ModSDK and Unity modules without copying them.
- `src/Mod/RuntimeLogic/ActionReceipt.cs`: pure lifecycle bookkeeping, linked into standalone tests. It waits for two distinct idle observations, respects native completion signals, and releases rejected/interrupted/removed actors without replay or refunds.
- `tests`: a console test runner. It loads no Unity or game assemblies and launches no game process.

## Commit contract

Staging and replacement only edit a draft. Commit validates all routes before starting any. Validation failure preserves the complete draft with zero starts. Prepared identities are checked again before each dispatch. Each completion includes actor ID, lifecycle generation and execution ID, preventing old callbacks from completing a later action by the same operator.

Native start exceptions can follow real effects. The coordinator enters Faulted, cancels only unstarted queued requests and never claims rollback. Faults remain until an explicit safe reset. Lifecycle reset invalidates bookkeeping; it does not stop an engine-owned action.

## Native bridge

The first submitted move uses Phoenix Point's existing TacticalViewState.ActivateAbility helper through Harmony reflection. That enters the native waiting state. Remaining concurrent moves use their own native MoveAbility.Activate in the same call stack. The native waiting callback holds while the batch is unsettled, including queued sequential requests. Normal global/camera readiness is still respected.

AbilityActivatingEvent acknowledges a request/cost phase only. AbilityExecutedEvent is matched by ability and reference identity of the actual submitted target; it records a completion signal without dispatching inside the callback. Native panic and other completion side effects may still follow, so settling requires subsequent idle observations.

The selected-state type is internal in the official SDK. Reflection reads the native forced-destination constraint rather than removing it. Planning and commits are blocked entirely in tutorial mode. Pending prompts, native input overrides, on-screen keyboard and inactive movement input also block new orders. The sequential pump checks modal restrictions but does not demand the normal movement input set while it intentionally owns the Waiting state.

## Reaction correctness boundary

The native overwatch singleton is set when its coroutine first advances, leaving a scheduled-but-not-yet-owned interval. Other movers can also leave an exposure while a reaction is serviced. Merely serializing later live checks is insufficient to preserve that earlier exposure. The preview refuses concurrent dispatch when overwatch is already armed and leaves full exposure-barrier integration unverified.

The Weapon.FireProjectile postfix only records hostile overwatch projectiles aimed at a batch actor. It changes no arguments, result or scheduler state and contains observer exceptions. It is evidence instrumentation, not a replacement combat rule.

## Dependencies

Runtime dependencies are provided by the installed game: its assembly, Unity modules and Harmony. There are no new third-party production packages. The .NET SDK and framework reference assemblies are build tools. New runtime dependencies require a rationale here and an explicit compatibility check.

## Verification

`build.ps1` runs standalone tests and compiles against the installed SDK. Manual runtime acceptance is deliberately separate and currently pending. No automated game launch, UI control or deployment is part of verification under the current user constraint.

The planning canvas participates in the game's EventSystem raycasts. A narrow IsCursorOverGUI postfix also ORs the result with a current-position hit test against this mod's visible panel, preventing the native cached-hover result from allowing a world command through the panel. It never removes native blocking. Live pointer behavior remains a manual acceptance check.

Concurrent dispatch is an explicit, default-off ModConfig experiment. Normal preview operation supports staged sequential execution and does not branch on hidden overwatch. The opt-in experiment retains the conservative engine-status guard for diagnostic testing only.
