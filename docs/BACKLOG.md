# Backlog

Ordered by priority. The order decides what comes next; there are no dates here.
Each item carries its acceptance evidence. An item is closed only when that evidence exists.

## P0 — a match that can be played and seen

### 1. Number painted into the kit texture, billboard deleted
**Accept:** a close-up capture shows a readable number on the chest, and `ShirtNumber` billboard code
is gone from the project. **Evidence:** picture + commit + the capture run id.
**Blocker:** needs the chest UV rectangle from the capture log.

### 2. Direct control proven inside a real match
**Accept:** a capture with `directControl=true` where the controlled player has moved away from his
kick-off position and the ball is with him. **Evidence:** picture + `BENCH`/log line.

### 3. Ball reception and turning with the ball
**Accept:** the controlled player takes the ball, keeps it while turning, and loses it on a tackle.
**Evidence:** capture.

### 4. One decision bound to its animation: pass and shot
**Accept:** the pass event and the pass motion happen on the same tick, shown in the log and visible in
the frame. **Evidence:** picture with the event tick printed next to it.

### 5. Device measurement of the full scene
**Accept:** one `BENCH` line with frame time p50, p95, 1% low, `load_ms`, `thermal`, from a real device
running 22 textured animated players. **Evidence:** the log line + run id.

### 6. HUD: score and clock
**Accept:** visible in the same video as the play. **Evidence:** video.

## P1 — quality of the football

### 7. Tackle, header, dribble and goalkeeper motions
**Accept:** each fires on its engine event and reads as the action. Procedural on the rig until real
motion capture arrives; declared as procedural in the report.

### 8. Player collisions and ball physics inside the fixed tick
**Accept:** no interpenetration over a full match, and the ball behaves plausibly on deflections.

### 9. Variety: several Rocketbox bodies, correct numbers per player, keeper kit
**Accept:** one picture with visibly different players and their own numbers.

### 10. Goalkeeper behaviour
**Accept:** the keeper narrows the angle, comes for crosses, and dives only when the shot demands it.

## P2 — foundations

### 11. Command buffer and replay modes (see `INTEGRITY_PLAN.md`)
### 12. Licence and asset register check in CI
### 13. Golden matches replayed in CI against recorded hashes

## Proposed additions, not yet started

- Substitutions and a bench, since a 90-minute match needs them.
- Camera presets: broadcast, tactical, player-follow.
- Kit editor: the user picks two colours and the kit textures are generated.
