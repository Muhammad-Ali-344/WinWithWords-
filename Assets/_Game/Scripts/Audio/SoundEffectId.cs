namespace WinWithWords.Audio
{
    /// <summary>
    /// Complete SFX catalog defined in Developer Specification Section 17.
    /// </summary>
    public enum SoundEffectId
    {
        ButtonClick = 0,
        AnswerLock = 1,
        AnswerCorrect = 2,
        AnswerIncorrect = 3,
        TimerWarning = 4,
        MatchStart = 5,
        ScreenTransition = 6,
        PlaneFlight = 7,
        PlaneFire = 8,
        PlaneExplosion = 9,
        Victory = 10,
        Defeat = 11
    }

    public enum MusicTrackId
    {
        None = 0,
        MenuTheme = 1,
        MatchTheme = 2
    }
}
