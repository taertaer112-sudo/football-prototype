# Bugs found by measurement

Every row was found by a number that did not make sense, not by reading the code. The "detected by"
column is what would catch it again.

| # | Bug | Fixed in | Before | After | Detected by |
|---|-----|----------|--------|-------|-------------|
| 1 | Goal kicks and corners were awarded to the wrong team: the restart code assumed the home side defends the +x goal, but home attacks +x | bc4cf08 | Home wins 11 / away 18 with identical formations; goals 3.62 | Home 5 / away 9, draws 26; goals 0.62 (the old rate rested on this bug) | Swapping the two formations and seeing the away side win anyway |
| 2 | Kick-off was a loose ball both teams sprinted for; the side processed first won it every time | f7bce76 | Home won 98.9% of kick-off possession | 55.6% (the remaining edge is that home starts both halves) | Counting possession ticks in the 10 s after every kick-off |
| 4 | Formation slots were clamped in **world** x (-24.5 to +46.5), so one side could drop 46.5 m into its own half while the other could only drop 24.5 m: home was forced high and exposed, away could sit deep and counter | (this commit) | 200 matches: home wins 27.5%, away 49.0%, goals 1.27 vs 1.71 | 40 matches: 13/13/14, goals 1.38 vs 1.57 (200-match run pending) | Grepping every magic pitch number after the restart bug, and clamping in the team's own frame instead of world space |
| 3 | The keeper caught anything within 4.4 m, so almost nothing went in except corner-flag shots | 6d2a26a (2.2 m), then 1.8 m / 2.0 m | Conversion 4% with a 4.4 m reach | 11.6-14% with a 1.8-2.0 m reach | Goals collapsing to 0.62 after bug 1 was fixed, while shots stayed at 15 |

| 5 | Kick-off possession was a trap: the opponents pressed a restart like open play, so the team starting with the ball lost it high. Home kicked off the match plus every restart after an away goal, so it was punished most | (this commit) | 200 matches: home wins 27%, away 46.5%, goals 1.16 vs 1.56 | 200 matches: home 31%, away 40%, goals 1.27 vs 1.41 (gap inside 10 points) | Giving the first-half kick-off to the away side as an experiment: the bias flipped to home, which proved the kick-off itself was the disadvantage |

| 6 | The ball-following term in the block shift was multiplied by the team's forward sign, so one side's block moved **toward** the ball and the other's moved **away** from it | (this commit) | Held-out 200 matches: home wins 29%, away 43.5%, goals 1.23 vs 1.49 | Held-out 200 matches: home 37%, away 38%, goals 1.49 vs 1.50 | Reading every line that mixes `Forward` with a world coordinate, after the clamp bug showed the pattern |

## What the numbers taught us

- **40 matches is not enough to judge symmetry.** A 40-match run showed 16 home wins to 17 away wins and
  looked balanced; 200 matches on the same build showed 59 home to 103 away. Symmetry claims need 200.
- **A metric that looks calibrated can be resting on a bug.** Goals were "in band" at 3.62 because the
  corner bug manufactured close-range chances. Fixing the bug dropped goals to 0.62 - the honest number
  was hiding behind the bug.
- **Never fix a metric by editing the metric.** The 88% pass-accuracy run was rejected because balls
  stopped going out of play entirely (0.1 per match instead of 20): the number improved because the
  failure mode was removed, not because the model got better.

## Held-out validation (seeds 203000-203199, never used in calibration)

| Metric | Value | Band |
|---|---|---|
| Goals | 2.99 (95% CI 2.74-3.24) | 2.5-3.5 |
| Shots | 28.2 | 20-30 |
| Pass accuracy | 83.9% | 80%+ |
| Fouls | 23.7 | 20-30 |
| Cards | 4.44 | 3-6 |
| Home / draws / away wins | 74 / 50 / 76 | within 10 points |
| Home vs away goals | 1.49 vs 1.50 | level |
| Shots from beyond 18 m | 27.5% | 30-40% (close) |

| 7 | Both sides drew from one shared random stream, so the side that draws first each tick got a different sequence from the side that draws second (the plan's A4 asks for a separate stream per player and decision) | branch phase2-own-rng (not merged) | 40 matches: home 12 / draws 12 / away 16 | 40 matches with separate streams: home 12 / draws 12 / away 16, goals 2.77 (200-match run pending) | Asking whether the bias could come from the random stream rather than from geometry |

| 8 | The defender line clamp was in world x (`-44.5 .. +26`), so one side could push 18.5 m further forward than the other and pressed higher up the pitch | (this commit) | 200 matches: home 27%, away 42.5%; per-side probe showed the away side taking 606 shots to home's 489 | 400 matches over two blocks: home 36.5%, away 42%, draws 21.5% (gap 4-7 points); per-side shots equal at 591/589 | Per-side counters on identical-team matches: shots was the only counter with a systematic gap |

## A lesson about sample size

Two held-out 200-match blocks on nearly the same build gave home/away win shares of 74/76 and then 54/97.
A single 200-match sample is not enough to declare the side bias fixed: the claim needs either several
blocks agreeing or 400+ matches. The earlier "held-out validation passes" statement was withdrawn on that
basis.

## Final state after bug 8 (two blocks of 200, same build)

| Metric | Block C | Block D | Band |
|---|---|---|---|
| Goals | 2.99 | 3.06 | 2.5-3.5 |
| Shots | 29.4 | 30.0 | 20-30 |
| Passes | 807 | 806 | ~800 |
| Pass accuracy | 88.4% | 88.3% | 80%+ (high vs the real 80-85%) |
| Fouls | 27.9 | 28.8 | 20-30 |
| Cards | 4.61 | 5.23 | 3-6 |
| Offside | 2.19 | 2.13 | 4-8 real, low |
| Home / draws / away | 70/46/84 | 76/40/84 | gap 4-7 points |

## Still open

- Pass accuracy sits at 88%, above the real 80-85% range.
- Offside sits at ~2.2 per match, below the real 4-8.
- Stoppage time and the penalty-area entry rules are unaudited.
- Interceptions fell to 18 per match after the receiver-anticipation change (was 35). Worth a look.
- Stoppage time and the penalty-area entry rules are unaudited.
