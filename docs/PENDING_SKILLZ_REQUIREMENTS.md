# Pending Real Skillz & Platform Requirements Tracker

> **Transparency Notice:** The official **Skillz Unity SDK (`v2026.0.294`)** and **Skillz Sync Server SDK (`com.skillz:sync-server-sdk:1.4.4`)** have been integrated and verified locally (including a signed Android Sandbox APK built with temporary dev Sandbox Game ID `103380` and a local 2-client TLS match against `winwithwords_sync_server.jar`). **However, local verification does NOT prove Skillz Cloud hosting compatibility, two-physical-phone Skillz Sandbox matchmaking, cash tournament eligibility, or store publishing.** Every cloud/account/publishing item below remains **PENDING** until client access and Skillz approval are completed.

| # | Spec Section | Requirement | Status | Blocking Dependency / Notes |
| :--- | :--- | :--- | :--- | :--- |
| 1 | Sec 10, 12 | Role-based access to client's **Skillz Developer Console** & official **Game ID** (Sandbox + Production) | **PENDING CLIENT ACCESS** | Client invite (must replace temporary dev Sandbox Game ID `103380`) |
| 2 | Sec 10 | Official **Skillz Unity SDK** installation & **Unity LTS version lock** | **COMPLETED (LOCAL)** | Locked on **Unity `2022.3.62f2` LTS** + official **Skillz SDK `v2026.0.294`** (`Assets/Skillz`, `SkillzSdkService.cs`) |
| 3 | Sec 07, 10 | Confirm **Real-Time (Synchronous)** gameplay format is enabled on client's Skillz Console game | **PENDING CLIENT ACCESS** | Requires official Game ID in client's Skillz Developer Console |
| 4 | Sec 07, 28 | Real-time multiplayer architecture (**Official Skillz Sync Server SDK `1.4.4`**, zero Photon) | **IMPLEMENTED LOCALLY — CLOUD HOSTING PENDING** | `Server/WinWithWordsSyncServer` + `SkillzSyncTransport` verified locally over TLS; requires **Docker Desktop** + **Skillz Sync Server activation (`integrations@skillz.com`)** |
| 5 | Sec 07, 25 | **Two-Device Skillz Sandbox Proof of Concept** (two physical phones joining the same live Skillz Sandbox match) | **PENDING PHASE G POC** | Items #1, #3, #4 (hosted Sandbox container) + two physical test devices |
| 6 | Sec 10, 02 | Official Skillz SDK lifecycle callbacks (`OnMatchWillBegin`, `SubmitScore`, `UpdatePlayersCurrentScore`, `DisplayTournamentResultsWithScore`, `AbortMatch`, `ReturnToSkillz`) | **WIRED IN SDK — SANDBOX DEVICE TEST PENDING** | Implemented in `SkillzSdkService.cs` & `MatchBootstrap.cs`; requires live 2-device Sandbox validation |
| 7 | Sec 11 | Real-money tournament configuration (**\$1, \$5, \$10** entry options), eligibility, platform restrictions, and account enablement | **PENDING SKILLZ REVIEW** | Controlled by Skillz; never hardcoded or guaranteed |
| 8 | Sec 13 | Mandatory **Skillz Splash branding** & SDK-driven tournament/matchmaking navigation compliance | **PENDING CLIENT ASSETS & QA** | Verify against official Skillz brand guidelines on device |
| 9 | Sec 23 | **Android distribution** through **Skillz Games** (package ID, client release keystore signing, target SDK compliance, sandbox vs production config) | **SANDBOX APK VERIFIED — RELEASE SIGNING PENDING** | Debug-signed Sandbox APK verified (`73/73` Gradle tasks); release requires client Skillz Console & client-owned signing keystore |
| 10 | Sec 01, 22 | **iOS publishing** under client's **Apple Developer Organization account** (Xcode archive, TestFlight, App Store submission) | **PENDING APPLE ORG ACCOUNT** | Client's Apple Org account approval + macOS Xcode build machine |
| 11 | Sec 28 | Written client sign-off on **proposed defaults** (Portrait mode, 10s timer, early transition rule, 100-question mix, `1,000 + up to 100` scoring/rounding formula, tie rules, disconnect rules, visual theme & plane animation) | **PENDING CLIENT APPROVAL** | Client review of `docs/PHASE1_CLIENT_CHECKLIST.md` |

---

## What IS Verified Locally Today
- **Authoritative Server (`Server/WinWithWordsSyncServer`):** Official Skillz Sync Server SDK `1.4.4`, Java 11, Netty TLS TCP (`10140`), Prometheus metrics (`10142`), FlatBuffers `1.12.0` (Opcodes `13` & `14`), Spock unit tests (`4/4 PASSED`), and full 2-client TLS match verified locally (`127.0.0.1:10140`).
- **Unity Client (`Assets/_Game`):** Official Skillz SDK `v2026.0.294` + `SkillzSyncTransport` wired to `CustomServerConnectionInfo` in `MatchBootstrap.cs`, with bounded auto-reconnect, TLS public-key pinning + fail-closed diagnostics, forfeit propagation (`Opcode 9`), and `UpdatePlayersCurrentScore` live reporting.
- **Deployment Prep:** `Dockerfile` (Linux AMD64, `amazoncorretto:11`, non-root `USER appl`, `EXPOSE 10140 10142`, `HEALTHCHECK`), `package-docker.ps1`, and `docs/SKILLZ_SYNC_DEPLOYMENT_GUIDE.md` prepared; awaiting local **Docker Desktop** installation and Skillz Support cloud activation (`integrations@skillz.com`).
