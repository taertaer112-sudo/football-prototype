# Mixamo asset plan (waiting on the user's decision)

Mixamo needs an Adobe account. Nothing here downloads or signs in on its own, and no account is
created in the user's name.

## State of the account
No Adobe or Mixamo account is connected to this project. Sign-in has to be the user's own Adobe ID,
either in the cloud browser or on their machine.

## What Mixamo gives that the current CC0 rig does not
- Photogrammetry-grade human bodies that read as real footballers, not a mannequin.
- Motion-captured clips, including football-specific ones the CC0 library does not have.
- A Humanoid rig Unity recognises, so clips retarget between characters without hand remapping.

## Required clips, by exact Mixamo search name
Goalkeeper is a separate rig in this project and needs its own set.

### Outfield, on the ball
| Need | Mixamo clip |
| --- | --- |
| Idle, waiting | Idle |
| Walk | Walking |
| Jog | Jogging |
| Sprint | Running |
| Short pass | Pass |
| Long pass / cross | Kick Ball / Soccer Pass |
| Shot | Shooting |
| First touch / control | Soccer Trap |
| Dribble | Dribble (or Running with ball) |
| Header | Header |
| Volley | Volley |

### Outfield, off the ball
| Need | Mixamo clip |
| --- | --- |
| Side shuffle, marking | Strafe Left / Strafe Right |
| Backpedal | Walking Backwards |
| Turn and run | Turn Left / Turn Right |
| Slide tackle | Slide Tackle |
| Standing tackle | Tackle |
| Shoulder challenge | Body Block |
| Jump | Jumping |
| Fall / get up | Falling / Getting Up |
| Celebrate goal | Victory / Celebration |

### Goalkeeper
| Need | Mixamo clip |
| --- | --- |
| Ready stance | Goalkeeper Idle |
| Dive left / right / high | Goalkeeper Dive |
| Catch | Catch |
| Punch clear | Punch |
| Roll out / throw | Throw |
| Goal kick | Kick Ball |

### Shared
| Need | Mixamo clip |
| --- | --- |
| Referee whistle pose | Stand and whistle (or Idle) |
| Substitution walk-off | Walking |

## Format to download
- FBX Binary, T-pose, 30 fps, without root motion for in-place locomotion; root motion only for
  the dive and slide clips if the engine drives displacement.
- One body per outfield variant is enough; variety can come from kit colour, height scale and
  face texture until more bodies are downloaded.

## Work needed after download
1. Import as Humanoid, confirm the avatar is valid for every clip.
2. Build an Animator Controller: Idle, Walk, Jog, Sprint blended on speed, plus one-shot triggers
   for pass, shot, tackle, header, celebrate, dive.
3. Replace the locomotion switching currently done by `PlayerAnimator` with Animator parameters,
   keeping the same speed input from the engine so nothing else changes.
