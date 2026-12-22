# Parallel plan

## What I can actually run at once

The honest limit is not the number of ideas, it is the number of things that can move without
touching the same files, plus the fact that **Unity work has one lane**: one editor licence, one
capture run at a time. Everything else can go wide.

| Track | Owns (files) | Depends on | Can run beside |
| --- | --- | --- | --- |
| A. Look: bodies, kits, numbers | `Assets/Scripts/PlayerModelFactory.cs`, `ShirtNumber.cs`, `Assets/Resources/Models/Rocketbox/**`, `docs/KIT_TEXTURE_MAP.md` | the capture run | B, C, D |
| B. Animation bound to decisions | `Assets/Scripts/PlayerAnimator.cs`, `Assets/Editor/CharacterSetup.cs`, `Assets/Resources/Animations/**` | clip import | A, C, D |
| C. Direct control and ball | `Assets/Scripts/MatchRuntimeDriver.cs`, a new `DirectControl*.cs`, `Match/Sim/**` | none | A, B, D |
| D. Measurement | `Assets/Scripts/GameLoopBenchmark.cs`, `.github/workflows/**`, `tools/**` | a build | A, B, C |
| E. Docs and registers | `docs/**` except `KIT_TEXTURE_MAP.md` | nothing | all |

Tracks A and C both want `MatchRuntimeDriver.cs`; that is the one real collision. The rule: **C owns
the driver**, A adds its code in its own file and asks C for one call site.

## Merge rules

1. One branch per track: `track-a-look`, `track-b-animation`, `track-c-control`, `track-d-measure`.
2. A track merges into `phase2` only when its own evidence exists (a picture, a number, a passing
   job). No track merges on "it compiles".
3. A track never edits another track's files. If it must, the change goes to the owner as a request.
4. `phase2` merges into `main` only through a pull request, never directly.
5. Two tracks never run the Unity capture at the same time: the licence fails and the run dies with
   `No valid Unity Editor license found`. One capture run at a time, queued by commit.

## What CI does without me

| Automatic | Where |
| --- | --- |
| Headless match self-test (20 checks) | `match-core.yml`, job `headless-core` |
| Architectural guard (no Random, Time.deltaTime, Input, Physics in the simulation) | `match-core.yml`, job `architecture-guard` |
| Android APK build with version and commit | `android-build.yml` |
| Match screenshots from the real engine under Xvfb | `editor-shots.yml` |
| Licence and asset register check | not yet written |

## What still needs me

- Reading the pictures and judging them (a human eye, or mine).
- Choosing clip-to-action mapping and tuning it.
- Anything that spends money or accepts a licence on the user's behalf.
- Running a device test: I have no device and no Test Lab access.

## Critical path

1. Capture run with the chest UV probe (done, numbers in hand).
2. Number painted into the texture, billboard deleted. Gate 1 closes.
3. In the same build: direct control + ball carry, so the match can be played, not only watched.
4. Then A (variety), B (clips for pass, shot, tackle, keeper) and D (device numbers) all open at once.

## Revised schedule

Assumptions: one Unity lane, capture runs take about 20 minutes each, two to three capture cycles
per hour at best, and no new blockers from assets.

| Week | Closed by the end of it |
| --- | --- |
| This week | Gate 1 (dressed players, numbers in the texture), direct control working, one device measurement of the full scene |
| Week 2 | Gate 2 (variety), gate 3 (pass, shot, tackle, keeper bound to decisions) |
| Week 3 | Gate 4 (playable match), collisions, keeper behaviour |
| Week 4 | Polish, performance tiers, and the replay foundation from `INTEGRITY_PLAN.md` |

That is **three to four weeks to a playable, dressed, animated 3D match**, which is shorter than my
earlier four to five because the parallel tracks and the automatic capture channel remove the waiting
between steps, not because the work got smaller.
