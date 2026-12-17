# KOTH Play Mode checks

Scripted regression checks for the KOTH prototype, run inside a **live Unity Editor** through the Unity CLI and the
`com.unity.pipeline` package. They join virtual gamepads, drive them, and log one line per check:

```
[CHECK] <name> PASS|FAIL <measured values>
```

These files live **outside `Assets/`** on purpose: Unity never compiles them, so a broken check can never break the
project build or block Play Mode. They are Roslyn script-eval files (top-level statements, `return` a status string),
not normal C# classes.

## Run

Needs: the Unity Editor open on this project, focused at least once after the last code change (an unfocused Editor
won't finish recompiling), and the [Unity CLI](https://unity.com) on PATH.

```bash
Tools/PlayModeChecks/run_checks.sh            # all checks
Tools/PlayModeChecks/run_checks.sh join move  # a subset (join must come first: it creates the players)
```

The runner: dry-run compiles every script against the current code → opens `KOTH_Prototype.unity` → enters Play Mode
with auto-tick (so it keeps running unfocused) → runs the checks in order → removes the virtual pads → prints every
`[CHECK]` line plus any console warnings/errors → exits Play Mode. Exit code 0 only if all checks passed.

One check by hand: `unity command script eval -- --file Tools/PlayModeChecks/join.cs` while in Play Mode.

## Checks

| File | What it proves | Milestone |
|---|---|---|
| `join.cs` | 4 pads → P0..P3 at `Spawn_01..04`, 5th ignored, 4 camera rigs, 1 audio listener | M1, M3 |
| `move.cs` | full tilt speed ~5, 30% tilt ~1.1, facing follows movement, stops and keeps facing on release | M2 |
| `climb.cs` | ground → summit via the front ramps, grounded at every waypoint | M2 |
| `camera.cs` | orbit yaw, pitch clamps -10/60, deoccluder vs the hill, summit blend + back, right stick ignored on summit, summit-relative steering | M3 |
| `hit.cs` | main attack knocks the target along the attacker→target vector on X and on Z; a `BreakableProp` reacts | M4 |
| `unplug_replug.cs` | unplug removes pawn + rig; replug respawns at the same spawn point | M1 |
| `cleanup.cs` | removes the virtual pads | — |

Checks measure through public API and position deltas, not private fields, so they keep working across the
Milestone 5 `CharacterPawn` refactor.

## Baselines

`baseline/` holds what the Milestone 5 refactor must not change:
- `pawn_surface.txt`: every `_pawn.X` the state machine uses (`grep -ho "_pawn\.[A-Za-z_]*" Assets/_Project/_Scripts/Player/States/*.cs | sort -u`).
- `playerpawn_prefab_blocks.txt`: the serialized `CharacterPawn` and `PlayerMotor` blocks of `PlayerPawn.prefab`.
