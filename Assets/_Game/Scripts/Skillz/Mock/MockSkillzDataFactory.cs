using System;
using System.Collections.Generic;
using WinWithWords.Core;

namespace WinWithWords.Skillz.Mock
{
    /// <summary>
    /// Generates clearly labeled dummy Skillz data for local development and automated testing.
    /// Strictly non-cash, non-authenticated placeholder data; never represents real Skillz accounts,
    /// production credentials, or real-money tournaments.
    /// </summary>
    public static class MockSkillzDataFactory
    {
        public const string MockPrefix = "[MOCK]";
        public const string MockEndpoint = "mock://local-realtime-sim";
        public const string MockConnectionToken = "MOCK_CONNECTION_TOKEN_DEV_ONLY";

        public static SkillzPlayerInfo CreateLocalPlayer()
        {
            return new SkillzPlayerInfo(
                playerId: "MOCK_PLAYER_LOCAL",
                displayName: "[MOCK] SkyPilot_You",
                avatarId: "mock_avatar_blue_jet",
                isLocalPlayer: true,
                isMockData: true);
        }

        public static SkillzPlayerInfo CreateOpponentPlayer(int opponentIndex = 0)
        {
            bool alternate = opponentIndex % 2 != 0;
            return new SkillzPlayerInfo(
                playerId: alternate ? "MOCK_PLAYER_OPPONENT_02" : "MOCK_PLAYER_OPPONENT_01",
                displayName: alternate ? "[MOCK] WordWing_Sim" : "[MOCK] AceRival_Sim",
                avatarId: alternate ? "mock_avatar_red_jet_b" : "mock_avatar_red_jet_a",
                isLocalPlayer: false,
                isMockData: true);
        }

        /// <summary>
        /// Returns clearly labeled non-cash practice/simulated tournament records for dev flow testing.
        /// Does not simulate cash entry fees, wallets, or real-money prizes.
        /// </summary>
        public static IReadOnlyList<SkillzTournamentInfo> CreateMockTournaments()
        {
            var baseParams = new Dictionary<string, string>
            {
                { "mode", "MOCK_REALTIME_1V1" },
                { "questions", MatchConfig.ConfirmedQuestionsPerMatch.ToString() },
                { "cash_enabled", "false" }
            };

            return new List<SkillzTournamentInfo>
            {
                new SkillzTournamentInfo(
                    tournamentId: "MOCK_TOURN_PRACTICE_01",
                    title: "[MOCK] Practice Word Battle",
                    displaySubtitle: "[MOCK] Dev Simulation Only - Non-Cash",
                    isPracticeOnly: true,
                    isRealTimeSynchronous: true,
                    matchParameters: baseParams,
                    isMockData: true),
                new SkillzTournamentInfo(
                    tournamentId: "MOCK_TOURN_SIM_LOBBY_A",
                    title: "[MOCK] Simulated 1v1 Lobby A",
                    displaySubtitle: "[MOCK] Dev Simulation Only - Non-Cash",
                    isPracticeOnly: true,
                    isRealTimeSynchronous: true,
                    matchParameters: baseParams,
                    isMockData: true),
                new SkillzTournamentInfo(
                    tournamentId: "MOCK_TOURN_SIM_LOBBY_B",
                    title: "[MOCK] Simulated 1v1 Lobby B",
                    displaySubtitle: "[MOCK] Dev Simulation Only - Non-Cash",
                    isPracticeOnly: true,
                    isRealTimeSynchronous: true,
                    matchParameters: baseParams,
                    isMockData: true)
            };
        }

        public static SkillzMatchInfo CreateMockMatch(
            int matchSequenceNumber,
            SkillzPlayerInfo localPlayer,
            SkillzPlayerInfo opponentPlayer,
            SkillzTournamentInfo tournament)
        {
            if (localPlayer == null)
                throw new ArgumentNullException(nameof(localPlayer));
            if (opponentPlayer == null)
                throw new ArgumentNullException(nameof(opponentPlayer));

            string matchId = $"MOCK_MATCH_{matchSequenceNumber:D4}";
            return new SkillzMatchInfo(
                matchId: matchId,
                localPlayer: localPlayer,
                opponentPlayer: opponentPlayer,
                tournament: tournament,
                isRealTimeSynchronous: true,
                connectionEndpoint: MockEndpoint,
                connectionToken: MockConnectionToken,
                environment: SkillzEnvironment.Sandbox,
                isMockData: true);
        }
    }
}
