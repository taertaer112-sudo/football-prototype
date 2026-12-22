# Calibration panel

One panel is the acceptance test. A change is accepted only when **every** row is green at once, on a
held-out seed block. A change that fixes one row and breaks another is rejected, not "a bit better".

| Metric | Band | Source |
|---|---|---|
| Goals per match | 2.5 - 3.5 | event log |
| Shots per match | 20 - 30 | event log |
| Shots on target | 30 - 45 % of shots | goals + keeper saves |
| Pass accuracy | 80 - 85 % | passes / completed |
| Possession (home) | 45 - 55 % | possession ticks |
| Fouls per match | 20 - 30 | event log |
| Cards per match | 3 - 6 | event log |
| Offsides per match | 4 - 8 | event log |
| Corners per match | 8 - 12 | phase log |
| Goal kicks per match | 10 - 20 | phase log |
| Throw-ins per match | 35 - 55 | phase log |
| Free kicks per match | 18 - 28 | phase log |
| Penalties per match | 0.15 - 0.4 | phase log |
| Woodwork per match | 0.3 - 0.6 | event log |

Rules:

1. The panel is checked with `--panel <seedStart> <count>`, which prints every row.
2. Calibration runs may use any seeds; the **verdict** run must use a block never used while tuning.
3. A metric that is wrong by a factor of five is a mechanics problem, not a constant: find the mechanism
   (as with clearances and the dribble-out, which produced 98 goal-line exits a match) before touching a
   probability.
4. Anything that cannot be measured on this panel is written down as an open shortfall, not reported as
   done.

## Where the panel stands (22 Dec 2026, seeds 272000+20 on `phase2`)

| Metric | Value | Band | State |
|---|---|---|---|
| goals | 2.40 | 2.5-3.5 | on the edge |
| shots | 28.4 | 20-30 | pass |
| on target | 24.3% | 30-45 | fail |
| pass accuracy | 88.9% | 80-85 | fail (known) |
| possession | 48.8% | 45-55 | pass |
| fouls | 28.6 | 20-30 | pass |
| cards | 4.40 | 3-6 | pass |
| offsides | 2.60 | 4-8 | fail (known) |
| corners | 11.9 | 8-12 | pass |
| goal kicks | 86.2 | 10-20 | fail |
| throw-ins | 47.5 | 35-55 | pass |
| free kicks | 12.5 | 18-28 | fail |
| penalties | 0.75 | 0.15-0.4 | fail |
| woodwork | 0.00 | 0.3-0.6 | fail |

## Open problems, with the number that proves each one

1. **145 balls leave the pitch per match; a real match has about 47.** The cause is measured, not guessed: the ball loses 0.7 m/s per second (velocity multiplied by 0.999 every tick), so a firm pass rolls about 100 m and every uncontrolled ball runs out. 85 of the 86 goal kicks per match follow a ball that crossed the line with no touch in the previous second.
2. **Shots and saves are one mechanic.** A save only counts now when the ball was heading into the goal (extrapolated to the goal plane); that took the reported saves from 170 a match to 4.5, which is a real match. On-target is still 24% because too few shots beat the keeper or the frame.
3. **The keeper's claim inside the six-yard box fires 75-184 times a match** depending on the ball physics: attackers carry the ball to him instead of deciding. This is a decision problem in the attacking third, not a keeper problem. Keeper coverage is not the cause: he covers the whole goal mouth from the shot point on 0.3% of shots.
4. **Clearances and passes are aimed at a direction, not at a patch of pitch.** Redirecting the clearance towards the touchline moved the exits to throw-ins (126 a match) instead of reducing them; capping and aiming it at a point took clearance-caused goal kicks from 49 to 4.3 but pass-caused exits from 37 to 65.

## The branch that carries the physics fix

`phase2-ball-friction` (not merged, not accepted): constant rolling deceleration of 3.2 m/s^2 (mu*g), and pass and clearance power derived as `v = sqrt(2 * a * d)` instead of a tuning constant. On its own it does what it should: goal kicks 94.7 to 33.5, carried-out exits 85 to 23, pass accuracy 94.4%. It cannot be merged until the decisions that were tuned against the old physics are rebuilt: with the ball retained, the attacking side camps in the opponent's box (shots 70, goals 14, fouls 68).
