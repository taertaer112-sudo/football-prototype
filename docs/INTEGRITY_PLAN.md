# The provable match

What this plan is for: making a match reproducible, so a bug can be replayed instead of described,
and so a claim about the simulation can be checked by someone else.

**Honest scope of the promise.** Determinism on the same device and the same build is achievable and
is what this plan delivers. Determinism **across different devices** needs fixed-point maths and is a
separate piece of work; nothing here claims it.

## Three rules for all new gameplay code

1. Gameplay systems read from a **command buffer** only. No `Input`, no `Time.deltaTime`, no
   `UnityEngine.Random`, and no physics outside the simulation tick.
2. A **fixed simulation tick** (30 or 60 Hz) independent of the render frame. Ball, collisions and
   the referee live inside it.
3. Every random draw comes from a **seeded PRNG**, with separate streams for AI decisions, shot
   error and the referee, all derived from the match seed.

## The eleven tasks

| # | Task | What it means when it is done |
| --- | --- | --- |
| 1 | Match manifest | Every match writes seed, build version, engine hash and the final state hash to one file |
| 2 | Command buffer | Input is recorded as timestamped commands; the simulation consumes nothing else |
| 3 | live / record / replay modes | The same engine runs in all three; only the command source changes |
| 4 | Checkpoint every 5 s | State snapshots allow replay from any point instead of from kick-off |
| 5 | Hash chain | Each checkpoint stores a hash of the previous one, so a tampered replay is detectable |
| 6 | Render-free replay | A replay runs headless, faster than real time, and produces the same final hash |
| 7 | Verification screen | In-app screen shows seed, tick count, state hash and whether a replay matched |
| 8 | Three golden matches in CI | Three recorded matches replay headless on every build and must match their hashes |
| 9 | Architectural guard | CI fails if `Random`, `Time.deltaTime`, `Input` or physics appear inside the simulation folder |
| 10 | Mid-range device measurement | Frame time and 1% low measured on a device that is not the fastest one available |
| 11 | Documentation | This file plus STATUS.md keep the honest state of each item |

## Six acceptance criteria

1. Two runs of the same seed on the same build produce the same final state hash.
2. A replay from a checkpoint produces the same hash as the live run from that point.
3. A tampered command buffer is detected by the hash chain and the verification screen says so.
4. The headless replay produces the same final hash as the rendered run.
5. The architectural guard fails a build that breaks rule 1, 2 or 3.
6. The golden matches run in CI in under the build's timeout and fail loudly on a mismatch.

## What exists today

The match engine already owns its own tick (`MatchState.TicksPerSecond = 60`), its own seeded RNG
(`Football.Match.Core.Rng`) and a state hash (`MatchEventLog.Hash`). The harness runs headless
matches in CI and the self-test suite passes. What is missing is the command buffer, the manifest,
the checkpoints, the replay modes and the guard.
