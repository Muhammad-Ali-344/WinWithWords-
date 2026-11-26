namespace WinWithWords.Core
{
    /// <summary>
    /// Competitive match states defined in Developer Specification Section 08.
    /// Disconnected and Terminated are explicit exceptional states.
    /// </summary>
    public enum MatchState
    {
        WaitingForPlayers = 0,
        Ready = 1,
        Countdown = 2,
        QuestionActive = 3,
        AnswerLocked = 4,
        QuestionCompleted = 5,
        MatchCompleted = 6,
        Results = 7,
        Disconnected = 8,
        Terminated = 9
    }

    /// <summary>
    /// Validated competitive outcome used as input to the Results screen and cosmetic plane animation.
    /// Never invented locally on network/SDK failure.
    /// </summary>
    public enum MatchOutcome
    {
        None = 0,
        Victory = 1,
        Defeat = 2,
        Tie = 3,
        Aborted = 4,
        Error = 5
    }

    /// <summary>
    /// Configurable rounding policy for speed-bonus calculation (requires client approval per Section 05 & 28).
    /// </summary>
    public enum ScoreRoundingPolicy
    {
        Floor = 0,
        RoundNearest = 1,
        Ceiling = 2
    }
}
