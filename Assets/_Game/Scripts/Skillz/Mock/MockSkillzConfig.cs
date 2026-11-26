namespace WinWithWords.Skillz.Mock
{
    /// <summary>
    /// Configuration and failure-injection toggles for the isolated Mock Skillz development environment.
    /// Never stores real Skillz credentials or production settings.
    /// </summary>
    public sealed class MockSkillzConfig
    {
        public const string DefaultMockGameId = "MOCK_GAME_ID_DEV_ONLY";

        public string MockGameId { get; set; } = DefaultMockGameId;
        public int SimulatedMatchmakingDelayMs { get; set; } = 1_500;

        // Failure simulation toggles for automated & manual resilience testing
        public bool SimulateInitializationFailure { get; set; }
        public bool SimulateMatchmakingFailure { get; set; }
        public bool SimulateOpponentNoShow { get; set; }
        public bool SimulateScoreSubmissionFailure { get; set; }

        public static MockSkillzConfig CreateDefault()
        {
            return new MockSkillzConfig();
        }
    }
}
