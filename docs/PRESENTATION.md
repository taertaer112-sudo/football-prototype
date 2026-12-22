# Presentation layer

What makes the stadium read as a football game instead of a prototype: light, grade, crowd, pitch
detail and broadcast framing. All of it is code, applied to the generated scene, so a rebuild is the
only thing needed to see it.

## Files

| File | What it does |
| --- | --- |
| `Assets/Scripts/Presentation/StadiumLook.cs` | Sun, sky, ambient, fog, floodlights and the post-processing profile (ACES, bloom, grade, vignette, depth of field), plus the pipeline settings both tiers depend on |
| `Assets/Scripts/Presentation/CrowdField.cs` | Places spectators on the seats that already exist and bakes them into meshes: 12 triangles each, no run-time cost |
| `Assets/Scripts/Presentation/CrowdQuality.cs` | Hides the upper corner bands on the reduced tier |
| `Assets/Scripts/Presentation/BroadcastFraming.cs` | The camera presets, in the numbers a television camera actually uses |
| `Assets/Editor/StadiumPresentationBuilder.cs` | Applies all of the above to the scene, writes the profile, crowd meshes and materials as assets |
| `Assets/Editor/PresentationShots.cs` | Renders every broadcast angle in daylight, and the main angle at dusk and at night |

`FootballBuilder.BuildScene` calls `StadiumPresentationBuilder.Apply(root)` at the end, and
`BuildAndroidCi` rebuilds the scene before building, so the APK and the screenshots show the same
stadium. Both are one-line additions; nothing in the match, the players or the animation is touched.

## Capture

```
xvfb-run -a -s "-screen 0 1280x720x24" \
  "$UNITY_ROOT/editors/$UNITY_VERSION/Editor/Unity" \
  -batchmode -projectPath "$GITHUB_WORKSPACE" \
  -executeMethod PresentationShots.Capture -logFile -
```

Pictures land in `/tmp/proj/out/presentation/`: `day_broadcast_main.png`, `day_broadcast_wide.png`,
`day_touchline_low.png`, `day_behind_goal.png`, `day_high_tactical.png`, `day_crowd_detail.png`,
`dusk_broadcast_main.png`, `night_broadcast_main.png`.

The existing match capture (`RenderMatch.Capture`) picks the layer up too, because it rebuilds the
scene: `teams_full.png` is the shot that shows all four stands and the crowd, and `broadcast.png`
shows the far stand and the light on the pitch.

Lines that must appear in the log:

```
[Presentation] lighting=Day sun=1.55 ambient=Skybox fog=on
[Presentation] post-process profile components=6 tonemap=ACES bloom=0.28 vignette=0.22 dof=False
[Presentation] crowd spectators=<n> groups=32 triangles=<n*12>
[Presentation] camera fov=36 post=True
[Presentation] pipeline URP-High hdr=True msaa=4 softShadows=True shadowDistance=160 cascades=4 additionalLights=4
[Presentation] pipeline URP-Mobile hdr=True msaa=2 softShadows=True shadowDistance=95 cascades=2 additionalLights=0
[Presentation] applied spectators=<n> crowdTriangles=<n*12> sceneTriangles=...
[Presentation] crowd tier=reduced hiddenGroups=32
[Presentation] shot day_broadcast_main pos=(0.0, 20.0, -60.0) fov=25 dof=True
[Presentation] budget triangles=... crowdMeshes=128 quality=Mobile pipeline=URP-Mobile
```

A shot with no `[Presentation]` line, or `spectators=0`, means the crowd was not built: check that
the `Stands` object still has children named `StandSouth`, `StandNorth`, `StandEast`, `StandWest`,
`CornerNE`, `CornerSE`, `CornerNW`, `CornerSW`, and that each one still has `SeatRow` children.

## Knobs

| Knob | Where | Default |
| --- | --- | --- |
| Crowd density | `CrowdField.Spacing` | 0.62 m |
| Empty seats | `CrowdField.EmptySeatChance` | 0.07 |
| Crowd cost | `CrowdField.TrianglesPerSpectator` x spectators | about 128k triangles |
| Time of day | `StadiumLook.TimeOfDay` | Day |
| Grade strength | `StadiumLook.ConfigureProfile` | bloom 0.28, vignette 0.22, contrast 12 |
| Broadcast angles | `BroadcastFraming.Presets` | six presets |

## Cost

The crowd is static geometry: it costs triangles and memory, not frames. About 10,700 spectators is
about 128k triangles and about 6 MB of vertex data, spread over 128 meshes and eight materials, with
shadows off and light probes off. Unity frustum-culls the sections behind the camera, so a normal
frame pays for roughly half of it. The reduced tier also drops the upper corner bands, about 1,100
spectators and 14k triangles, which is a small safety valve rather than a real LOD: if a device
measurement says the crowd costs frames, the honest lever is `CrowdField.Spacing`, which changes the
density everywhere instead of emptying the top of the stands.

HDR is now on for the mobile tier as well, which is what ACES and bloom need to do anything. That is
the one change here with a real frame cost on a phone, and it is a single flag in
`StadiumPresentationBuilder.ApplyPipeline` if a device measurement says otherwise.

## Generated assets

`Assets/Generated/Crowd/*.asset` and `Assets/Settings/Resources/IOEF-PostProcess.asset` are written
by the builder, the same way `Assets/Textures/*` already are. They are regenerated on every build, so
they do not need to be committed; a committed scene that points at them shows missing references
until the next rebuild, which both the capture and the APK now do.
