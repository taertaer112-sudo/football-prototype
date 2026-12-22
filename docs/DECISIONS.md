# Decisions

Each entry: what was decided, why, and the alternatives that were rejected.

## D1. One match engine, three modes
**Decided:** a single simulation with three presentations (direct control, broadcast, AI).
**Why:** three engines drift apart and double every fix.
**Rejected:** a separate arcade engine for the watch mode.

## D2. Deterministic seeded PRNG inside the engine
**Decided:** every random draw comes from `Football.Match.Core.Rng`, seeded per match.
**Why:** a bug that cannot be replayed cannot be fixed with confidence.
**Rejected:** `UnityEngine.Random`, which is global, unseeded and shared with presentation code.

## D3. Headless harness as the source of truth for statistics
**Decided:** the simulation runs in a plain .NET harness in CI, 500-match blocks, CSVs kept in the repo.
**Why:** the editor is slow and not deterministic; the harness runs thousands of matches in minutes.
**Rejected:** measuring through the game build, which mixes rendering with simulation.

## D4. Player bodies from Rocketbox (MIT) rather than a paid pack
**Decided:** Microsoft Rocketbox avatars plus their motion capture.
**Why:** MIT licence, direct download without an account, Humanoid rig, real recorded motion.
**Rejected:** Ready Player Me (service shut down 31 Jan 2026), the itch.io Quaternius pack (download
requires a browser session that cannot be transferred), paid packs (no budget approved).

## D5. Keep the CC0 Universal Animation Library as the fallback rig
**Decided:** keep the glTF mannequin and its 46 clips in the project as a declared fallback.
**Why:** a missing asset must never stop a build from running; the fallback is visible in the log.
**Rejected:** deleting the old path, which would turn a missing asset into a crash.

## D6. Numbers as a decal on the chest, not a world-space label
**Decided:** generate the digit texture in code and glue a 26x30 cm quad to the spine bone.
**Why:** a label above the head is not a shirt number and blocks the camera.
**Rejected:** painting the whole body in the team colour (destroys the face and hands), a world-space
TextMesh (the version the user rejected).

## D7. Capture the match in the editor under Xvfb
**Decided:** `RenderMatch.Capture` enters play mode, advances the simulation by fixed amounts and
writes PNGs, uploaded as a CI artifact.
**Why:** Firebase cannot photograph a Unity surface, and a build passing says nothing about the screen.
**Rejected:** waiting for a device run for every visual question.

## D8. Never tint the whole avatar
**Decided:** team colour goes on a ring on the grass and on the clothing materials only.
**Why:** a single-colour body reads as a plastic mannequin, which the charter forbids.
**Rejected:** the first attempt, which painted every renderer.

## 2026-12-22 — Football clips: root motion, rejected takes, rig limits

- **Horizontal root motion is stripped at import** (`lockRootPositionXZ`, `lockRootRotation` on every
  take), vertical is kept. The match engine owns player positions; a clip that carries 113 cm of
  baked travel (Cosindra `gk_dive`, `header`) would otherwise slide the body away from the spot the
  engine put it on, and the same clip would look different at 30 and 120 fps.
- **`shot_fake` and `header` are not in the controller.** Measured off the FBX: hips travel 2.3 cm
  and the head 8.7 cm. Neither is a football action; keeping them would put a pose on screen and
  call it motion. The files stay as a record.
- **`tackle` is the approach, not the tackle.** Anderson `18_Defending_01` is a crouch and a lunge
  with 25.9 cm of foot slide. The plan stays Anderson Defending_01 → `fall_impact` → standing up.
- **Missing bones are accepted, not hidden.** Rocketbox has no twist or metacarpal bones, so those
  curves are dropped and strong forearm twists will read flat.

## 2026-12-22 — Get-up clip and the tackle chain

- The get-up clip (`Move_get_up_from_the_ground`, CC0, KinemIQ) is imported with Unity's own
  humanoid mapping, not the written Manny map: its rig has three spine bones and none of the twist
  bones, so a map that names `spine_05` would name a bone that is not there.
- The tackle chain is Defending_01 (approach) → fall_impact (the ground) → get_up (recovery). The
  fall half is a GLB on its own rig and is not wired yet, so today a foul plays the get-up only.
- A goal plays the celebration clip on the scorer.

## 2026-12-22 — Header and shot fake are composed, not designed

Corrected measurement: `throw_in` is sound. The 30 cm the first pass called foot slide is a change
of stance, a step, not a planted foot dragging, so the clip is back in use and the anti-slide note
is withdrawn.

No free clip exists for a header, a slide tackle or a shot fake (10,783 clips searched). Buying is
refused, and no redistributed Mixamo file is used because its licence is not sound. Therefore:

- **Header is composed**: the body lean and the neck and head snap are driven additively on the rig
  at the moment the engine decides a header, rather than played from a designed clip. A header has
  to show the head travelling to the ball, not a player standing still.
- **Shot fake is composed**: the dribble clip plus a fast change of direction inside it. The motion
  is the dribble; the fake is the timing, which the engine owns.
- **Slide tackle stays the three-part imitation**: Defending_01 approach → fall_impact → get_up,
  the best free approximation available.

## 2026-12-22 — The Anderson pack is out; everything in the repo is CC0 or MIT

The Anderson Rohr pack 05 could not stay in a public repository: its licence forbids
redistribution. It is gone, along with the twenty CMU clips, and with them the cross-repository
token the build used to fetch them. The public repository now carries only CC0 and MIT assets, so
anyone can clone it and build.

The trade-off, written down because it changes what a shot looks like: the CC0 replacement for a
shot is a general power kick with the leg raised 67 cm, not a designed football strike. With the
ball at the foot it reads as a shot; it is not the same thing.

`dribble_run` (CC0) is the only loop in the set, so it drives locomotion rather than a one-shot.

Four CC0 replacements arrived as binary glTF (`shoot_kick.glb`, `celebration_cheer.glb`,
`throw_overhand.glb`, `gk_catch.glb`). This project has only the runtime gltfast package, so a .glb
cannot become an AnimationClip or an animator state. They stay out of the repository until FBX
exports exist.

## 2026-12-22 — The glTF problem is gone; the tackle chain is complete

The four CC0 replacements arrived again as FBX (converted from the .glb with Blender 4.2.1 LTS,
motion identical to within 0.42 cm), so they import as Humanoid clips and become animator states:
Shoot, Celebrate, ThrowIn, GkCatch. `fall_impact` arrived as FBX too and replaces the old .glb, so
every motion in the project is now a single format.

A foul now plays the whole chain: fall_impact, then GetUp one second later. Both are CC0 and both
fire because the engine decided the foul.

## 2026-12-22 — Licence evidence, corrected

An earlier CREDITS line in this repository said "everything in this folder is CC0". That was wrong:
four Cosindra clips are in the folder and their licence is not CC0 and has not been read. The line
is corrected and every clip now carries its own row with a column that says whether the licence was
verified in the repository. None of them has been.

The rule from here: a clip is only described as CC0 or MIT in this repository when its licence text
is committed beside it.

## 2026-12-22 — Cosindra out of the public repository, and out of its history

Cosindra's own page says: "Do not redistribute or sell the animation files themselves, either on
their own or inside another asset pack." Four of their clips (pass, gk_dive, header, shot_fake) were
in this public repository, which is redistribution. They are removed, and the history is rebuilt as
a single fresh commit so no earlier commit still carries them.

Cost, stated plainly: Pass and the goalkeeper dive now have no clip, because both were Cosindra.
They are out of the animator controller until CC0 replacements are sourced and looked at.

Rule from here: no clip is described as CC0 or MIT in this repository unless its licence link is in
CREDITS.txt.
