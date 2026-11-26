using System;
using System.Collections.Generic;

namespace WinWithWords.Core
{
    /// <summary>
    /// Enforces legal match lifecycle transitions per Developer Specification Section 08.
    /// Pure C# so it can run identically on Unity client, EditMode tests, or an authoritative C# server.
    /// </summary>
    public sealed class MatchStateMachine
    {
        private static readonly Dictionary<MatchState, HashSet<MatchState>> AllowedTransitions =
            new Dictionary<MatchState, HashSet<MatchState>>
            {
                {
                    MatchState.WaitingForPlayers,
                    new HashSet<MatchState>
                    {
                        MatchState.Ready,
                        MatchState.Disconnected,
                        MatchState.Terminated
                    }
                },
                {
                    MatchState.Ready,
                    new HashSet<MatchState>
                    {
                        MatchState.Countdown,
                        MatchState.Disconnected,
                        MatchState.Terminated
                    }
                },
                {
                    MatchState.Countdown,
                    new HashSet<MatchState>
                    {
                        MatchState.QuestionActive,
                        MatchState.Disconnected,
                        MatchState.Terminated
                    }
                },
                {
                    MatchState.QuestionActive,
                    new HashSet<MatchState>
                    {
                        MatchState.AnswerLocked,
                        MatchState.QuestionCompleted,
                        MatchState.Disconnected,
                        MatchState.Terminated
                    }
                },
                {
                    MatchState.AnswerLocked,
                    new HashSet<MatchState>
                    {
                        MatchState.QuestionCompleted,
                        MatchState.Disconnected,
                        MatchState.Terminated
                    }
                },
                {
                    MatchState.QuestionCompleted,
                    new HashSet<MatchState>
                    {
                        MatchState.QuestionActive,
                        MatchState.MatchCompleted,
                        MatchState.Disconnected,
                        MatchState.Terminated
                    }
                },
                {
                    MatchState.MatchCompleted,
                    new HashSet<MatchState>
                    {
                        MatchState.Results,
                        MatchState.Terminated
                    }
                },
                {
                    MatchState.Results,
                    new HashSet<MatchState>()
                },
                {
                    MatchState.Disconnected,
                    new HashSet<MatchState>
                    {
                        MatchState.WaitingForPlayers,
                        MatchState.Ready,
                        MatchState.Countdown,
                        MatchState.QuestionActive,
                        MatchState.AnswerLocked,
                        MatchState.QuestionCompleted,
                        MatchState.MatchCompleted,
                        MatchState.Terminated
                    }
                },
                {
                    MatchState.Terminated,
                    new HashSet<MatchState>()
                }
            };

        public MatchState CurrentState { get; private set; }
        public MatchState? PreviousActiveStateBeforeDisconnect { get; private set; }

        public event Action<MatchState, MatchState> StateChanged;

        public MatchStateMachine(MatchState initialState = MatchState.WaitingForPlayers)
        {
            CurrentState = initialState;
        }

        public bool CanTransitionTo(MatchState targetState)
        {
            if (targetState == CurrentState)
                return false;

            return AllowedTransitions.TryGetValue(CurrentState, out HashSet<MatchState> targets)
                   && targets.Contains(targetState);
        }

        public bool TryTransitionTo(MatchState targetState)
        {
            if (!CanTransitionTo(targetState))
                return false;

            MatchState previous = CurrentState;
            if (targetState == MatchState.Disconnected && previous != MatchState.Disconnected)
            {
                PreviousActiveStateBeforeDisconnect = previous;
            }
            else if (previous == MatchState.Disconnected && targetState != MatchState.Terminated)
            {
                PreviousActiveStateBeforeDisconnect = null;
            }

            CurrentState = targetState;
            StateChanged?.Invoke(previous, targetState);
            return true;
        }

        public void TransitionTo(MatchState targetState)
        {
            if (!TryTransitionTo(targetState))
            {
                throw new InvalidOperationException(
                    $"Illegal match state transition from '{CurrentState}' to '{targetState}'.");
            }
        }

        public bool IsTerminal => CurrentState == MatchState.Results || CurrentState == MatchState.Terminated;
    }
}
