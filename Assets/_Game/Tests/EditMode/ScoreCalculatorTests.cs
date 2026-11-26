using NUnit.Framework;
using WinWithWords.Core;

namespace WinWithWords.Tests.EditMode
{
    public sealed class ScoreCalculatorTests
    {
        [Test]
        public void SpecSection05Examples_MatchExactProposedNumbers()
        {
            var config = MatchConfig.CreateProposedDefaults();
            var calc = new ScoreCalculator(config);

            // Spec Section 05: "correct answer with 8 seconds left = 1,080; with 3 seconds left = 1,030"
            Assert.AreEqual(1080, calc.CalculateQuestionScore(isCorrect: true, isLateOrUnanswered: false, remainingTimeMs: 8000));
            Assert.AreEqual(1030, calc.CalculateQuestionScore(isCorrect: true, isLateOrUnanswered: false, remainingTimeMs: 3000));

            // Spec Section 05: "Maximum theoretical score = 8,800"
            Assert.AreEqual(1100, calc.MaxQuestionScore);
            Assert.AreEqual(8800, calc.MaxTheoreticalMatchScore);
        }

        [Test]
        public void WrongLateOrUnanswered_AlwaysAwardsZero()
        {
            var calc = new ScoreCalculator(MatchConfig.CreateProposedDefaults());

            Assert.AreEqual(0, calc.CalculateQuestionScore(isCorrect: false, isLateOrUnanswered: false, remainingTimeMs: 9500));
            Assert.AreEqual(0, calc.CalculateQuestionScore(isCorrect: true, isLateOrUnanswered: true, remainingTimeMs: 5000));
            Assert.AreEqual(0, calc.CalculateQuestionScore(isCorrect: false, isLateOrUnanswered: true, remainingTimeMs: 0));
        }

        [Test]
        public void OutOfBoundsRemainingTime_IsSafelyClamped()
        {
            var calc = new ScoreCalculator(MatchConfig.CreateProposedDefaults());

            Assert.AreEqual(1100, calc.CalculateQuestionScore(true, false, remainingTimeMs: 999999));
            Assert.AreEqual(1000, calc.CalculateQuestionScore(true, false, remainingTimeMs: -500));
        }

        [Test]
        public void AuthoritativeRemainingTime_NeverExceedsDurationOrDropsBelowZero()
        {
            var calc = new ScoreCalculator(MatchConfig.CreateProposedDefaults());

            Assert.AreEqual(8000, calc.CalculateAuthoritativeRemainingMs(deadlineServerTimeMs: 20000, receivedServerTimeMs: 12000));
            Assert.AreEqual(0, calc.CalculateAuthoritativeRemainingMs(deadlineServerTimeMs: 20000, receivedServerTimeMs: 20500));
            Assert.AreEqual(10000, calc.CalculateAuthoritativeRemainingMs(deadlineServerTimeMs: 20000, receivedServerTimeMs: 5000));
        }
    }
}
