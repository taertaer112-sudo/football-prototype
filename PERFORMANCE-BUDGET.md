# Performance budget — binding for Phase 2

Branch `phase2`, taken from the frozen Phase 1 commit `63fdd28` (tag `phase1-accepted`).
Every number below is a **ceiling**, not a target to negotiate per feature. A task that does not fit
its ceiling does not ship; a ceiling is raised only by a documented change and a review.

Two rules sit above every number here:

1. **Simulation is not rendering.** `Simulation Tick` runs at a fixed 60 Hz and is the only thing that
   decides the match. `Rendering FPS` only draws it. A 30 Hz device and a 120 Hz device must produce
   the same match from the same seed.
2. **No frame rate bought with quality.** Dropping a quality axis below its floor to reach an FPS
   number is a failed build, not a pass.

## Device classes

| Class | Reference device | Target | Frame budget |
| --- | --- | --- | --- |
| T0 minimum supported | Samsung Galaxy Tab A7 10.4 (2020), SM-T500 — Snapdragon 662, Adreno 610, 3 GB, 2000x1200 @60 Hz | 30 FPS | 33.3 ms |
| T1 mid-high | Snapdragon 778G class, 8 GB, 120 Hz | 60 FPS | 16.6 ms |
| T2 strong | Snapdragon 8 Gen 1 class, 12 GB, 120 Hz | 90 FPS | 11.1 ms |
| T3 flagship | Snapdragon 8 Gen 3 class, 12-16 GB, 120-165 Hz | 120 FPS | 8.3 ms |

Only T0 hardware is in hand today. T1-T3 are open items: their numbers stay unmeasured until a device
of that class exists. The T0 screen is 60 Hz, so **90 and 120 FPS cannot be measured on it at all**.

## CPU / GPU split per frame (15 % headroom already inside)

| | T0 | T1 | T2 | T3 |
| --- | --- | --- | --- | --- |
| CPU main thread | 8.0 ms | 4.5 ms | 3.5 ms | 2.5 ms |
| GPU | 24.0 ms | 11.0 ms | 7.0 ms | 5.5 ms |

## Simulation budgets (fixed 60 Hz tick)

| Item | Ceiling |
| --- | --- |
| Whole tick (22 players, ball, rules) | 1.20 ms |
| AI decision per player | 0.05 ms average, 0.20 ms hard cap |
| Ball and contact physics | 0.35 ms |
| Allocations in the core per tick | 0 bytes (no per-tick GC) |

## Render budgets

| | T0 | T1 | T2 | T3 |
| --- | --- | --- | --- | --- |
| Draw calls | 250 | 400 | 600 | 800 |
| Triangles per frame | 350 k | 800 k | 1.5 M | 2.5 M |
| Skinned players visible | 10 | 16 | 22 | 22 |
| Bones per player | 40 | 60 | 80 | 90 |
| Texture memory | 220 MB | 400 MB | 700 MB | 1.0 GB |
| Total app memory (RSS) | 900 MB | 1.5 GB | 2.2 GB | 3.0 GB |
| Shadow cascades x resolution | 1 x 1024 | 2 x 2048 | 4 x 2048 | 4 x 4096 |
| Render scale | 0.70 | 1.00 | 1.00 | 1.00 |
| MSAA | off | 2x | 2x | 4x |

T0 memory is the hardest constraint on that tablet: Android kills the app when it goes over its
headroom, so 900 MB RSS is a hard ceiling, not a preference.

## What a measurement must contain

Per quality level, on a real device of that class: average FPS, 1 % low FPS, frame time (and its
maximum), memory (and peak), thermal and power after 20 minutes, and stability across a full match.
Pass conditions: 1 % low at least 85 % of the target for T1-T3, at least 25 FPS for T0; frame rate
drop from minute 5 to minute 90 below 10 %.

A number measured on the desktop editor is a **CPU/simulation proxy** and is always labelled that
way. No number is reported as device performance before it is measured on that device.

## Quality axes and their floors

Eight axes, four levels: characters, clothing and materials, grass/pitch/stands, crowd and
environment, shadows/lighting/reflections, VFX and collisions, LOD and detail loading, resolution and
frame rate. Each axis has a declared floor per class; no axis goes below its floor in any level.
