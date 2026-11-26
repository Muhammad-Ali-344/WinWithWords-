# Real Skillz SDK Adapter Specification (PENDING CLIENT ACCESS)

> **Status:** `UNVERIFIED / NOT IMPLEMENTED` — Waiting on client Skillz Developer Console access, Sandbox Game ID, Real-Time game format confirmation, and the official `sdk_unity_<VERSION>.unitypackage`.

## Isolation Rule
When the official Skillz Unity SDK is imported into `Assets/ThirdParty/Skillz/`, its adapter MUST live in this folder under its own dedicated assembly:

- **Assembly:** `Assets/_Game/Scripts/Skillz/Real/WinWithWords.Skillz.Real.asmdef`
- **References:** `WinWithWords.Core`, `WinWithWords.Skillz` (Contracts), and the imported Skillz SDK assembly.
- **Forbidden References:** MUST NOT reference `WinWithWords.Skillz.Mock`.

## Required `SkillzSdkService : ISkillzService` Mapping (Verify Against Exact Downloaded SDK Version)

| Contract Member (`ISkillzService`) | Official Skillz Unity SDK Mapping (To Verify on SDK Import) |
| :--- | :--- |
| `IsMockProvider` | Always `false`. |
| `Initialize(gameId, env)` | Single-init guard; configure Skillz Game ID + Sandbox/Production environment from non-committed environment config. |
| `LaunchSkillzUI()` | `SkillzCrossPlatform.LaunchSkillz()` |
| `MatchWillBegin` | Wire from `SkillzMatchDelegate.OnMatchWillBegin(Match matchInfo)`; verify `matchInfo.IsCustomSynchronousMatch` and map `CustomServerConnectionInfo` + players into `SkillzMatchInfo`. |
| `GetAvailableTournaments()` | Return empty read-only list (Skillz native UI owns tournament selection and authorized entry fees). |
| `SubmitScore(score, ok, fail)` | `SkillzCrossPlatform.SubmitScore(score, onSuccess, onFailure)` (or Sync Server authoritative reporting if Skillz Sync Server is selected) with duplicate-submit guard. |
| `DisplayTournamentResultsWithScore(score)` | `SkillzCrossPlatform.DisplayTournamentResultsWithScore(score)` fallback when `SubmitScore` fails. |
| `AbortMatch(reason)` | `SkillzCrossPlatform.AbortMatch()` / approved real-time abort flow. |
| `ReturnToSkillz()` | `SkillzCrossPlatform.ReturnToSkillz()` |
| `SkillzWillExit` | Wire from `SkillzMatchDelegate.OnSkillzWillExit()`. |

## Swapping From Mock to Real (Zero Gameplay Rewrites)
`WinWithWords.Gameplay` and `WinWithWords.UI` reference **only** `WinWithWords.Skillz` (Contracts). Swapping from `MockSkillzService` to `SkillzSdkService` happens in a single Composition Root bootstrap class once real Skillz SDK verification passes.
