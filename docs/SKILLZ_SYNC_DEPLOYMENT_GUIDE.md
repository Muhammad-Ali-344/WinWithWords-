# Win With Words — Skillz Sync Server Cloud Deployment & Activation Guide

> **Scope & Honesty Notice:** Local testing (`winwithwords_sync_server.jar` + two local Unity TLS clients on `127.0.0.1:10140`) verifies our protocol, TLS pinning, authoritative question/timer sync, and scoring logic. **Local testing does NOT prove Skillz Cloud hosting compatibility or two-phone internet matchmaking.** Full end-to-end verification requires completing the Skillz Cloud Activation and Sandbox Deployment steps below.

---

## 1. Official Skillz Cloud Hosting & Container Requirements

Based on official Skillz Sync Server documentation (`docs.skillz.com` and `github.com/skillz/skillz-example-sync-server`):

| Requirement | Official Skillz Specification | Win With Words Status |
| :--- | :--- | :--- |
| **Hosting Infrastructure** | Skillz hosts Sync Server containers on **AWS EC2 + Kubernetes** | Ready for packaging |
| **Target Architecture** | **Linux AMD64 (`--platform linux/amd64`)** Docker image | Configured in `Dockerfile` & `package-docker.ps1` |
| **Base Runtime** | Java 11 (`FROM amazoncorretto:11`) | Configured in `Server/WinWithWordsSyncServer/Dockerfile` |
| **Container User** | Must run as **non-root user** (`USER appl`, UID `1000`) | Configured in `Dockerfile` |
| **Exposed Network Port** | Single IPv4 **TLS-enabled TCP** game port (`10140`) | Configured (`EXPOSE 10140 10142`; `10142` is local Prometheus/healthcheck) |
| **Healthcheck** | Prometheus metrics on `localhost:10142/metrics` via `/realtime-server/healthcheck.sh` | Configured with LF line endings and Docker `HEALTHCHECK` |
| **Upload Archive Format** | Docker image saved via `docker save` as `.tar` / `.tar.gz` archive | Automated by `Server/WinWithWordsSyncServer/package-docker.ps1` |
| **TLS Certificates** | Private RSA key + X.509 cert bundled in `server.jar` classpath (`Sync.crt` / `Sync.key`), never committed to Git | `.gitignore` blocks all `*.crt`/`*.key`/`*.pem`; must generate private prod/sandbox cert before upload |

---

## 2. Skillz Developer Console & Cloud Activation Process

Installing the Skillz Unity SDK does **not** automatically enable Sync Server hosting. Before deploying to Skillz Sandbox or Production, the **Client (Account Owner)** must complete the following:

1. **Skillz Developer Console Game Setup (`developers.skillz.com`):**
   - Create or configure the official **Win With Words** game under the client's organization account (replacing the temporary developer test Sandbox Game ID `103380`).
   - Confirm the game's **Gameplay Format** is configured as **Real-Time (Synchronous)** (not Async Turn-Based).
2. **Required Console Roles & Permissions:**
   - **Account Owner / Admin** on the client's Skillz organization to invite developers and authorize hosting requests.
   - Game-level permissions for engineering:
     - **Upload Game Builds** (Android APK / iOS IPA + Sync Server Docker archives)
     - **Configure Sandbox** / Game Settings
     - **Sync Game Changes to Production** (held strictly by Client / Release Owner — never triggered without written authorization).
3. **Skillz Support Activation Request (`integrations@skillz.com`):**
   - Contact Skillz Developer Support / Integrations (`integrations@skillz.com`) referencing the official **Game ID** to request:
     - **Skillz Sync Server** feature activation on the Game ID (Sandbox first, Production later).
     - Server image upload access in the Skillz Developer Console (or Skillz-managed deployment intake instructions).
     - Confirmation of current Skillz Sync Server SDK version compatibility (`com.skillz:sync-server-sdk:1.4.4`) and any AWS region/sizing quotas.

---

## 3. Sandbox Deployment & Verification Workflow (Phase G)

Do **NOT** upload to Production until Sandbox passes end-to-end on two physical devices.

1. **Rotate TLS Certificates (Sandbox-Specific):**
   - Generate a fresh RSA-4096 certificate and private key locally (outside Git):
     ```powershell
     openssl req -new -newkey rsa:4096 -x509 -sha256 -days 1000 -nodes `
       -subj "/CN=WinWithWordsSandbox" `
       -out Server\WinWithWordsSyncServer\winwithwords_sync_server\resources\certs\Sync.crt `
       -keyout Server\WinWithWordsSyncServer\winwithwords_sync_server\resources\certs\Sync.key
     ```
   - Extract the certificate's public key hex and update `MatchBootstrap`'s TLS configuration (`ExpectedCommonName = "WinWithWordsSandbox"`, `PinnedPublicKeyHex = <hex>`, `AllowSelfSignedForDevelopment = false` or pinned self-signed cert verification).
2. **Build & Smoke-Test Linux AMD64 Container Locally:**
   - Install **Docker Desktop for Windows**: https://www.docker.com/products/docker-desktop/
   - Run `Server\WinWithWordsSyncServer\package-docker.ps1` to run Spock tests, build `server.jar`, build `--platform linux/amd64`, and export `winwithwords_sync_server_<date>.tar(.gz)`.
   - Run locally:
     ```powershell
     docker run --rm -p 10140:10140 -p 10142:10142 winwithwords_sync_server
     curl http://127.0.0.1:10142/metrics
     ```
   - Run a 2-client local TLS test against the running Docker container on `127.0.0.1:10140`.
3. **Upload to Skillz Sandbox Console:**
   - Upload the verified `.tar` / `.tar.gz` image to the client's Skillz Developer Console **Sandbox** environment for the official Game ID.
   - Verify Skillz spins up the container and reports healthy metrics.
4. **Configure Unity Client for Client Sandbox Game ID:**
   - Update `SkillzSettings` (`Game ID` = client's official Sandbox Game ID, `Environment = Sandbox`).
   - Confirm `MatchBootstrap` is set to `AutoUseSkillzSyncWhenEndpointProvided` (never `ForceLocalSyncServerForTesting` in builds).
   - Build signed Android Sandbox APK (and iOS IPA once Apple Org account is available).
5. **Two-Physical-Device Skillz Sandbox Proof of Concept:**
   - Install the Sandbox build on **two physical phones** logged into two distinct Skillz Sandbox accounts.
   - Enter the same Real-Time Sandbox tournament simultaneously.
   - Verify `SkillzCrossPlatform.GetMatchInfo()` returns a non-null `CustomServerConnectionInfo` (`ServerIp`, `ServerPort`, `MatchToken`).
   - Verify both phones complete TLS handshake (`MatchSuccess`), receive 8 identical synchronized questions with identical option order, enforce 10s deadlines, reject duplicate/late answers, update live scores, complete with Skillz native `MatchOver`, and return cleanly to the Skillz results UI.

---

## 4. Exact Client-Side Dependencies Checklist

| # | Dependency | Owner | Needed For |
| :--- | :--- | :--- | :--- |
| 1 | Client **Skillz Developer Console** role-based invite + official **Game ID** | Client (Golda) | Replacing temporary test Game ID `103380` |
| 2 | **Real-Time (Synchronous)** gameplay format enabled on the Game ID | Client + Skillz | Receiving `CustomServerConnectionInfo` at match launch |
| 3 | **Skillz Sync Server hosting activation** via `integrations@skillz.com` | Client + Skillz Support | Deploying Docker image to Skillz Sandbox/Production |
| 4 | Client-owned **Android release signing keystore** (and Sandbox/Prod TLS certs) | Client / DevOps | Release Android APK/AAB signing and private TLS pinning |
| 5 | Client **Apple Developer Organization account** + macOS/Xcode access | Client (Golda) | iOS Skillz builds, TestFlight, App Store submission |
| 6 | Written sign-off on **Section 28 proposed gameplay defaults** (10s timer, scoring formula, tie rules, 100-question mix) | Client (Golda) | Finalizing server & client match configuration |
| 7 | **Two physical test devices** with distinct Skillz Sandbox accounts | QA / Dev | Phase G two-device Sandbox multiplayer proof of concept |
| 8 | Removal of editor-only `com.coplaydev.unity-mcp` package before final client handover | Engineering | Clean production dependency tree |
