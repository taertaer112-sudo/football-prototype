using UnityEngine;

/// <summary>
/// Starts the match driver and the benchmark in whatever scene is loaded, so a build runs an AI
/// against AI match with no input and no scene wiring. Declared scaffolding: it is how the engine
/// reaches the device, not a final game flow.
/// </summary>
public static class MatchRuntimeBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Object.FindObjectOfType<MatchRuntimeDriver>() != null) return;
        GameObject go = new GameObject("MatchRuntime");
        go.AddComponent<MatchRuntimeDriver>();
        go.AddComponent<GameLoopBenchmark>();
    }
}
