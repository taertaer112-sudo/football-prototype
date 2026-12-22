# Status

Every row carries its own state, the commit, the build it landed in, and the evidence. A row is only
`Verified` when something outside the code shows it: a picture, a measured number, a device run.

States: Planned · In Progress · Implemented · Built · Automated Tests Passed · Device Tested · Verified · Approved

| Item | State | Commit | Build | Evidence |
| --- | --- | --- | --- | --- |
| Match engine, one engine three modes | Automated Tests Passed | `phase1-accepted` / `63fdd28` | — | `Tools/HeadlessTests` 20/20; CI job `headless-core` |
| Calibration panel (14 metrics with bands) | Automated Tests Passed | `phase2` | — | `CALIBRATION-PANEL.md`, `tools/calib-results/*.csv` |
| Deterministic PRNG for the match | Implemented | `phase2` | — | `Match/Core/Rng.cs` |
| Fixed simulation tick (60 Hz) | Implemented | `phase2` | — | `MatchState.TicksPerSecond = 60` |
| Integrity guard in CI | Implemented | `2d94005` | run 51028425809 | `tools/architecture-guard.sh` prints `ARCHITECTURE GUARD: clean` |
| Integrity plan (provable match) | Planned | `2d94005` | — | `docs/INTEGRITY_PLAN.md`, nothing implemented yet |
| Real human player models (Rocketbox, MIT) | Verified | `106715f` | editor shots 51024310168 | `broadcast.png`, `player_closeup_a.png` show human bodies in the stadium |
| Team kits painted into the avatar colour map | Verified | `91573ed` | editor shots 51051091056 | blue and red shirts and shorts, keeper in yellow |
| Shirt numbers painted into the kit texture | Verified | `91573ed` | editor shots 51051091056 | number 9 and 8 readable on the chest in `player_closeup_b.png` |
| Head rendered as skin, not a black cut-out | Verified | `63b1224` | editor shots 51070388844 | faces are skin-coloured in `player_closeup_b.png` |
| Avatar materials under URP | Verified | `f169e04` | editor shots 51039250010 | bodies stopped rendering black |
| Shirt number billboard (replaced) | Removed | `8cc0546` | — | replaced by the number painted into the kit texture |
| Rig animated in a running match | In Progress | `7227d90` | editor shots 51026413861 | `render.log`: H7 moved 2.3 m and matchSeconds 4 to 5 between frames; the pose changed between b and c at the same position |
| Locomotion clips Idle/Walk/Run/Sprint | Implemented | `8a72b88` | — | Rocketbox `idle_breathe_01`, `walk_neutral_01`, `run_neutral_01`, `run_fast_01` |
| Pass / Shoot / Tackle / Goalkeeper clips | Planned | — | — | **missing from every licensed source we have**; needs Mixamo or another recorded source |
| Broadcast camera following the ball | Verified | `106715f` | editor shots 51024310168 | `broadcast.png` |
| Direct player control | Planned | — | — | not started |
| Player collisions and physics | Planned | — | — | not started |
| Device performance measurement with 22 animated players | Planned | — | — | last measured numbers predate the avatars |
| Sports avatars wearing a football kit (8 faces, 2 bodies, per-player build) | Built | `c8673cd` | editor shots 51102632528 | blue and red striped kits with socks and boots, different faces; `PLAYERMODEL head ... loaded=True` for 8 atlases |
| Players never inside each other | Verified | `4564a2a` | editor shots 51106029408 | no two team rings overlap; enforced in `MatchSimulation.ResolveBodyCollisions` every tick |
| One body per player in the capture | Implemented | `c06c5c1` | — | the capture reuses the scene's driver; two drivers were building 44 bodies, which is why two reds wore 9 |
| Real idle instead of the model's A-pose | Implemented | `c06c5c1` | — | sports avatars imported as Humanoid and the Animator takes the avatar from the model asset; **not seen in a picture yet** |
| Ten football clips imported and bound to engine decisions | Implemented | `6bd1039` | — | `Animations/Football/*.fbx` with `docs/manny_humanoid_mapping.json`; one animator state per action. **Retarget quality not seen yet** |
| Kit texture patches on socks, shorts and shoulder | In Progress | `c06c5c1` | — | probe prints the shorts/socks/sleeve atlas rectangles; the map is redrawn from them next |
| Grey band across the frame | Implemented | `262ff55` | — | front wall uses the run-off colour; the capture now rebuilds the scene first |
| GitHub Actions budget | Blocked | — | — | 2,014 of 2,000 free minutes used in December; every job fails before it starts until the plan resets or billing is added |
| Documentation set (charter, status, decisions, assets) | Implemented | this commit | — | this file and its neighbours |

## Weekly progress

The rate that matters is closed items per week, with what blocked the rest.

| Week | Closed | Blocked | Rate (closed/week) | Note |
| --- | --- | --- | --- | --- |
| 22 Dec 2026 (partial, first day of phase 2 3D work) | Real human avatars in the match (Rocketbox, MIT); rig animating in a running match; team kits painted into the avatar colour map; keeper colour; broadcast camera; screenshot channel in CI; integrity guard in CI; CMU clips imported with the manual bone map; benchmark line carries load time and thermal readings | Shirt number inside the texture (needs the chest UV rectangle); direct control; collisions; device performance with the full scene | 9 | The first day closed the visual foundation: before it the match had primitives, now it has dressed humans that run |

### What is blocked and why

| Item | Blocked by | What unblocks it |
| --- | --- | --- |
| Number painted into the texture | the chest UV rectangle is not measured yet | the `UVPROBE` line from the capture run, then paint and delete the billboard |
| Pass / shoot / tackle / keeper clips | CMU covers kick, run, walk, dive and throw but not tackle, keeper or header | procedural rig work now; Mixamo later replaces only the clips |
| Device performance on the full scene | no run yet with avatars, textures and animation | one Firebase run of the newest APK |
