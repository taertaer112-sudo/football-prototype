# Kit texture map

The Rocketbox avatar is skinned to one colour map, `m002_body_color.png` (1024x1024). The kit is drawn
**inside that map**, not with geometry stuck on the body. This file records where each region is, so
the next person does not have to rediscover it.

## Regions measured on the original map

| Region | Pixels (x0,x1,y0,y1) | What it is |
| --- | --- | --- |
| Shirt | 330, 695, 0, 862 | the striped torso front and back, with the collar opening at about y=430 |
| Trousers left | 0, 285, 0, 255 | one trouser leg |
| Trousers right | 742, 1024, 0, 255 | the other trouser leg |
| Arms | 0, 300 and 724, 1024, y 260 to 700 | bare skin |
| Shoes | 200, 430 and 600, 830, y 700 to 1024 | trainers |
| Hair | the dark patch inside the shirt band at about (455, 500) | scalp seen through the collar |

## How a kit is produced

1. Take the original map.
2. Inside the shirt region, recolour only the light low-saturation pixels, so the folds and the stripe
   lines survive: `out = (0.45 + 0.65 * luminance) * teamColour`.
3. Leave skin, hair and shoes untouched.
4. Save as `kit_home.png`, `kit_away.png`, `kit_keeper.png`.

The three files are in `Assets/Resources/Models/Rocketbox/Textures/` and are chosen per player by
side and role in `PlayerModelFactory`.

## What is not done yet

The shirt number is still a billboard quad pinned to the chest bone. Painting the number into this map
needs the UV of the chest area, which has not been measured yet; guessing would put a number on the
back or on a sleeve. The billboard is the readable path until the UV map is measured.
