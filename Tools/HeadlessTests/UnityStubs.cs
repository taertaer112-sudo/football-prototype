using System;

// The match core is plain C# on purpose, so the project's own self-test can run without the editor.
// These stubs are the whole of the editor surface the test touches.
namespace UnityEngine
{
    public static class Debug
    {
        public static void Log(object m) { Console.WriteLine(m); }
        public static void LogError(object m) { Console.WriteLine(m); }
        public static void LogWarning(object m) { Console.WriteLine(m); }
    }

    public static class Application
    {
        public static bool isBatchMode { get { return true; } }
    }
}

namespace UnityEditor
{
    public static class EditorApplication
    {
        public static void Exit(int code) { Environment.Exit(code); }
    }
}
