# Verification record — APK v0.1.0 (build 13)

Every number below was produced by running the tool on the downloaded artifact, not copied from a log.

| Field | Value |
|---|---|
| Release | https://github.com/taertaer112-sudo/football-prototype-unity/releases/tag/v0.1.0-13 |
| APK | `FootballPrototype.apk` |
| Size | 29,102,162 bytes (27.8 MiB) |
| SHA-256 | `11d1437e3d73c1cfba463f6b4ef1ad803484a3aface6b2fe49640f0f4f7208f3` |
| Package | `com.ioef.footballproto` |
| versionCode / versionName | 1 / 1.0 |
| minSdk / targetSdk / compileSdk | 26 / 36 / 36 |
| Launchable activity | `com.unity3d.player.UnityPlayerGameActivity` |
| Native code | `arm64-v8a` only (libil2cpp.so 46.6 MB, libunity.so 20.8 MB) |
| Signature | Verified, APK Signature Scheme v2, 1 signer, CN=Android Debug |
| Scene in APK | assets/bin/Data/level0.split0/1 + sharedassets0.assets (Stadium.unity) |
| Build engine | Unity 6000.7.1f1, URP 17.7.0, IL2CPP, ARM64 |
| Source commit | 5ade350d6573923c63a4241e0c636da18a2d86be |
| CI run | https://github.com/taertaer112-sudo/football-prototype-unity/actions/runs/50706782566 |

## What this does and does not prove

- Built: yes, GitHub Actions produced the APK with IL2CPP/ARM64.
- Inspected: yes, package metadata, signature, native ABIs and packaged scene verified.
- Rendered: yes, the scene was rendered from the Unity editor (Xvfb + Mesa llvmpipe) and inspected visually.
- Installed and run on a physical Android device: **no**, not yet done.
- Performance measured on real hardware: **no**. The 3-5 FPS numbers in editor renders come from software rendering without a GPU and say nothing about device performance.
- The APK is signed with Unity's debug keystore: fine for sideloading, not for Play Store distribution.

## Local build note

The sandbox this project was authored in has 1 CPU and 1.9 GB RAM. Scene building and rendering work there, but the Gradle packaging step is killed with exit 137 (OOM) once the editor and the Gradle JVM are resident together. That is why the APK is built on CI.
