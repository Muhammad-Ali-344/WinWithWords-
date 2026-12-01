using System;
using System.Collections;
using System.Collections.Generic;

namespace SkillzSDK.Internal.API
{
	/// <summary>
	/// Represents platform-agnostic Skillz APIs for asynchronous matches.
	/// </summary>
	internal interface IAsyncAPI
	{
		IRandom Random
		{
			get;
		}

		bool IsMatchInProgress
		{
			get;
		}

		float SkillzMusicVolume
		{
			get;
			set;
		}

		float SoundEffectsVolume
		{
			get;
			set;
		}

		void LaunchSkillz();

		Hashtable GetMatchRules();

		Match GetMatchInfo();

		void AbortMatch();

		void UpdatePlayersCurrentScore(string score);

		void UpdatePlayersCurrentScore(int score);

		void UpdatePlayersCurrentScore(float score);

		void DisplayTournamentResultsWithScore(string score);

		void DisplayTournamentResultsWithScore(int score);

		void DisplayTournamentResultsWithScore(float score);

		void AbortBotMatch(string botScore);

		void AbortBotMatch(int botScore);

		void AbortBotMatch(float botScore);

		void ReportFinalScoreForBotMatch(string playerScore, string botScore);

		void ReportFinalScoreForBotMatch(int playerScore, int botScore);

		void ReportFinalScoreForBotMatch(float playerScore, float botScore);

		void SubmitScore(string score, Action successCallback, Action<string> failureCallback);
		void SubmitScore(int score, Action successCallback, Action<string> failureCallback);

		void SubmitScore(float score, Action successCallback, Action<string> failureCallback);

		bool EndReplay();

		bool ReturnToSkillz();

		string SDKVersionShort();

		Player GetPlayer();

		void AddMetadataForMatchInProgress(string metadataJson, bool forMatchInProgress);

		void SetSkillzBackgroundMusic(string fileName);

		void GetProgressionUserData(string progressionNamespace, List<string> userDataKeys, Action<Dictionary<string, ProgressionValue>> successCallback, Action<string> failureCallback);

		void UpdateProgressionUserData(string progressionNamespace, Dictionary<string, object> userDataUpdates, Action successCallback, Action<string> failureCallback);

		void GetCurrentSeason(Action<Season> successCallback, Action<string> failureCallback);

		void GetPreviousSeasons(int count, Action<List<Season>> successCallback, Action<string> failureCallback);

		void GetNextSeasons(int count, Action<List<Season>> successCallback, Action<string> failureCallback);

		// --- Unity telemetry bridge ---

		/// <summary>
		/// Notify the SDK that the game scene has finished loading and the first
		/// playable frame has been drawn. Used by ground-truth dashboards to
		/// detect silent game-load failures (no NotifyGameLoaded after match_will_begin).
		/// </summary>
		void NotifyGameLoaded();

		/// <summary>
		/// Notify the SDK that the game failed to load (caught C# exception in
		/// the game's bootstrap path). Routed to Datadog as an error and to the
		/// host app's Crashlytics as a custom key.
		/// </summary>
		void NotifyGameLoadFailed(string reason);

		/// <summary>
		/// Generic telemetry escape hatch. Routes a custom event to the SDK's
		/// observability sinks (Datadog RUM, Crashlytics breadcrumbs, EventIngestion).
		/// Severity is "info" | "warn" | "error". Subject to rate-limiting.
		/// </summary>
		void LogTelemetry(string name, IDictionary<string, string> attributes, string severity);
	}
}
