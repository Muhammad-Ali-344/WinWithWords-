# Pending Real Skillz & Platform Requirements Tracker

> **Transparency Notice:** Development is currently progressing using the isolated **`WinWithWords.Skillz.Mock`** environment. **NO real Skillz SDK integration, real-time server connectivity, cash tournament eligibility, or store publishing requirement below has been verified yet.** Every item below remains **PENDING** until client access and official SDK verification are completed.

| # | Spec Section | Requirement | Status | Blocking Dependency |
| :--- | :--- | :--- | :--- | :--- |
| 1 | Sec 10, 12 | Role-based access to client's **Skillz Developer Console** & authorized **Game ID** (Sandbox + Production) | **PENDING CLIENT ACCESS** | Client invite (no personal developer accounts) |
| 2 | Sec 10 | Official **Skillz Unity SDK `.unitypackage`** download & **Unity LTS version lock** (verify Unity `6000.0` vs **Unity `2022.3 LTS`**) | **PENDING SDK CHECK** | Exact SDK package & release notes from Skillz Console |
| 3 | Sec 07, 10 | Confirm **Real-Time (Synchronous)** gameplay format is enabled on client's Skillz Console game | **PENDING CLIENT ACCESS** | Skillz Console game configuration |
| 4 | Sec 07, 28 | Select & verify real-time multiplayer architecture (**Skillz Sync Server** vs **Custom Authoritative Server** vs **Photon**) | **PENDING VERIFICATION** | Skillz Console real-time options + client hosting approval |
| 5 | Sec 07, 25 | **Two-Device Skillz Sandbox Proof of Concept** (two physical devices joining the same live Skillz sandbox match) | **PENDING POC** | Items #1–#4 + two physical test devices |
| 6 | Sec 10, 02 | Verify official Skillz callbacks (`OnMatchWillBegin`, `SubmitScore`, `DisplayTournamentResultsWithScore`, `AbortMatch`, `ReturnToSkillz`, randomness API) | **PENDING SDK IMPORT** | Official Skillz SDK `.unitypackage` |
| 7 | Sec 11 | Real-money tournament configuration (**\$1, \$5, \$10** entry options), eligibility, platform restrictions, and account enablement | **PENDING SKILLZ REVIEW** | Controlled by Skillz; never hardcoded or guaranteed |
| 8 | Sec 13 | Mandatory **Skillz Splash branding** & SDK-driven tournament/matchmaking navigation compliance | **PENDING SDK & ASSETS** | Official Skillz brand guidelines & SDK |
| 9 | Sec 23 | **Android distribution** through **Skillz Games** (package ID, signing, target SDK compliance, sandbox vs production config) | **PENDING RELEASE PREP** | Client Skillz Console & client-owned signing keystore |
| 10 | Sec 01, 22 | **iOS publishing** under client's **Apple Developer Organization account** (Xcode archive, TestFlight, App Store submission) | **PENDING APPLE ORG ACCOUNT** | Client's Apple Org account approval + macOS Xcode build machine |
| 11 | Sec 28 | Written client sign-off on **proposed defaults** (Portrait mode, 10s timer, early transition rule, 100-question mix, scoring/rounding formula, tie rules, disconnect grace window, visual theme & plane animation) | **PENDING CLIENT APPROVAL** | Client review of `docs/PHASE1_CLIENT_CHECKLIST.md` |

---

## What IS Safe to Build & Verify Now (Mock Skillz Mode)
- Pure C# match rules, state machine, configurable timer/scoring math, and 11-event networking protocol contracts.
- Original verified English word trivia database + automated schema/duplicate/ambiguity validator.
- Complete game flow & UI screens running against `ISkillzService` (Contracts) + `IMultiplayerTransport` (Contracts) using isolated Mock providers clearly badged `[MOCK]`.
- Results-only 2D plane battle animation, VFX, and audio controls.
- Automated NUnit EditMode & PlayMode tests verifying core gameplay and resilience against simulated failures.
