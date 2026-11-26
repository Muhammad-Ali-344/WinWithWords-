using System;
using NUnit.Framework;
using WinWithWords.Core;

namespace WinWithWords.Tests.EditMode
{
    public sealed class MatchStateMachineTests
    {
        [Test]
        public void FullHappyPath_FollowsSection08Sequence()
        {
            var sm = new MatchStateMachine();
            int changeCount = 0;
            sm.StateChanged += (from, to) => changeCount++;

            Assert.AreEqual(MatchState.WaitingForPlayers, sm.CurrentState);
            sm.TransitionTo(MatchState.Ready);
            sm.TransitionTo(MatchState.Countdown);
            sm.TransitionTo(MatchState.QuestionActive);
            sm.TransitionTo(MatchState.AnswerLocked);
            sm.TransitionTo(MatchState.QuestionCompleted);
            sm.TransitionTo(MatchState.QuestionActive);
            sm.TransitionTo(MatchState.QuestionCompleted); // Unanswered timeout path
            sm.TransitionTo(MatchState.MatchCompleted);
            sm.TransitionTo(MatchState.Results);

            Assert.AreEqual(MatchState.Results, sm.CurrentState);
            Assert.IsTrue(sm.IsTerminal);
            Assert.AreEqual(9, changeCount);
        }

        [Test]
        public void IllegalTransition_ThrowsAndDoesNotMutateState()
        {
            var sm = new MatchStateMachine();

            Assert.IsFalse(sm.TryTransitionTo(MatchState.QuestionActive));
            Assert.Throws<InvalidOperationException>(() => sm.TransitionTo(MatchState.Results));
            Assert.AreEqual(MatchState.WaitingForPlayers, sm.CurrentState);
        }

        [Test]
        public void DisconnectAndReconnect_TracksPreviousActiveStateAndRecovers()
        {
            var sm = new MatchStateMachine();
            sm.TransitionTo(MatchState.Ready);
            sm.TransitionTo(MatchState.Countdown);
            sm.TransitionTo(MatchState.QuestionActive);

            sm.TransitionTo(MatchState.Disconnected);
            Assert.AreEqual(MatchState.QuestionActive, sm.PreviousActiveStateBeforeDisconnect);

            sm.TransitionTo(MatchState.QuestionActive);
            Assert.IsNull(sm.PreviousActiveStateBeforeDisconnect);
            Assert.AreEqual(MatchState.QuestionActive, sm.CurrentState);
        }

        [Test]
        public void TerminalStates_RejectFurtherTransitions()
        {
            var sm = new MatchStateMachine();
            sm.TransitionTo(MatchState.Terminated);

            Assert.IsTrue(sm.IsTerminal);
            Assert.IsFalse(sm.TryTransitionTo(MatchState.WaitingForPlayers));
            Assert.IsFalse(sm.TryTransitionTo(MatchState.Results));
        }
    }
}
