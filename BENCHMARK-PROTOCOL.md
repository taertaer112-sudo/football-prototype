# Game Loop benchmark - device protocol

The headless harness measures the simulation loop only (CPU). Frame rate and a black screen can only be
measured on a device, so this is the instrument for that run.

## What runs

`Assets/Scripts/GameLoopBenchmark.cs` attached to any GameObject in the test scene:

1. warms up 5 s (shader compilation, texture upload),
2. measures 60 s with `targetFrameRate = 0` and `vSyncCount = 0` (the device ceiling, not a capped number),
3. samples the real rendered frame every 10th frame into a 64x36 render texture and averages its luminance,
4. writes one line to `Application.persistentDataPath/bench.txt` and to logcat.

## Reading the line

```
BENCH device=... gpu=... tier=... frames=... fps_p50=.. fps_p95=.. fps_1pct_low=.. frame_ms_p50=.. mean_luma=.. black_screen=no
```

- `fps_p50` / `fps_p95` / `fps_1pct_low`: median, 95th percentile and the mean of the worst 1% of frames.
- `mean_luma` under 0.02 with a live scene means the frame is black: that is the black-screen test, measured,
  not eyeballed.
- Acceptance for the T0 device (Samsung SM-T500): `fps_p50 >= 30`, `fps_1pct_low >= 25`, `black_screen=no`.

## Running it

1. Build with the Android workflow (Unity 6, IL2CPP, ARM64) and install the APK.
2. Launch, wait 70 s, then pull the line: `adb shell run-as <package> cat files/bench.txt`.
3. Record device model, GPU and tier with the line, and keep the raw line in `tools/calib-results/`.

## What this does not prove

It does not prove thermal stability over a 20-minute session, and it does not measure T1-T3 hardware we do
not have. Both stay open until a device of that class is measured.
