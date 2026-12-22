using Football.Match.EditorTools;

namespace Football.HeadlessTests
{
    /// <summary>
    /// Runs the project's own self-test (Assets/Editor/MatchSelfTest.cs) with no Unity editor, so CI
    /// gates every push on the match core in seconds instead of waiting for a licensed editor job.
    /// Exit code 0 means every check passed.
    /// </summary>
    public static class Program
    {
        public static void Main()
        {
            MatchSelfTest.Run();
        }
    }
}
