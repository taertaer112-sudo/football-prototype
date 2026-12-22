# Football Prototype — Unity 6 (URP)

Phase-1 technical prototype: a 3D football pitch, a physics ball, a broadcast camera and a
match HUD, built procedurally in C# (no external art assets, no asset licences to track).

- Unity **6000.7.1f1** (Unity 6 LTS), URP **17.7.0**
- Scene: `Assets/Scenes/Stadium.unity` (pitch 105x68 m, goals 7.32x2.44 m, 12-row stands on four sides,
  4 floodlight masts, ball with Rigidbody/SphereCollider, broadcast camera, score/clock/FPS HUD)
- Quality tiers: `Assets/Settings/Resources/URP-High.asset` (HDR, MSAA 4x, shadows 160 m, 4 cascades,
  4 additional lights) and `URP-Mobile.asset` (no HDR, MSAA 2x, shadows 95 m, 2 cascades).
  `QualitySelector` picks at runtime: >= 6 cores, >= 4 GB RAM and shader level >= 45 -> High.

## Build locally (Unity CLI)

```sh
U=/path/to/Unity
$U -batchmode -nographics -quit -projectPath . -executeMethod FootballBuilder.BuildSceneOnly
$U -batchmode -nographics -quit -projectPath . -executeMethod FootballBuilder.BuildAndroidOnly
```

## Build on CI (recommended)

`.github/workflows/android-build.yml` builds an APK with `game-ci/unity-builder` on GitHub runners
(IL2CPP + ARM64). Add these repository secrets:

- `UNITY_EMAIL` and `UNITY_PASSWORD` — the Unity account (simplest with Unity 6, whose licensing
  client no longer emits a `.ulf` file), **or**
- `UNITY_LICENSE` — a `.ulf` obtained from https://license.unity3d.com/manual if you prefer the
  manual activation route.

Why CI: the local sandbox this project was authored on has 1 CPU and 1.9 GB RAM. Scene building and
rendering work there, but the Gradle packaging step is killed with `exit 137` (OOM) once the editor
and the Gradle JVM are resident together. The project itself builds up to that point with zero errors.
