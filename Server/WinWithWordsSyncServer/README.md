# Win With Words — Authoritative Skillz Sync Server

Authoritative 1v1 real-time trivia server built on the official **Skillz Sync Server SDK (`com.skillz:sync-server-sdk:1.4.+`)**, Java 11, Netty TLS TCP, and FlatBuffers `1.12.0`.

## Requirements
- **Java 11** (`sourceCompatibility = 1.11`, matches Unity `2022.3.62f2`'s bundled OpenJDK 11 and `Dockerfile` `amazoncorretto:11`).
- **Docker Desktop** (required to build and verify the Linux AMD64 container image archive for Skillz hosting):
  - Official download: https://www.docker.com/products/docker-desktop/
- **GitHub Packages Token (for online dependency downloads only):**
  - `build.gradle` reads `SKILLZ_PACKAGES_USER` and `SKILLZ_PACKAGES_TOKEN` from environment variables or a **gitignored** `Server/WinWithWordsSyncServer/gradle.properties` file (`gpr.user=...`, `gpr.key=...`).
  - Never hardcode or commit personal access tokens into `build.gradle`.
  - If `com.skillz:sync-server-sdk:1.4.4` is already cached in `GRADLE_USER_HOME`, pass `--offline`.

## TLS Certificates (Required Before Building JAR or Docker Image)
Certificate and private key files (`*.crt`, `*.key`, `*.pem`) are **gitignored** and must never be committed to source control.

Generate a fresh RSA-4096 self-signed key pair locally into `winwithwords_sync_server/resources/certs/`:
```powershell
openssl req -new -newkey rsa:4096 -x509 -sha256 -days 1000 -nodes `
  -subj "/CN=WinWithWordsSync" `
  -out winwithwords_sync_server/resources/certs/Sync.crt `
  -keyout winwithwords_sync_server/resources/certs/Sync.key
```
Then extract the matching public key hex / Common Name and configure Unity's `SkillzSyncTlsConfig` (in `MatchBootstrap` or your Sandbox/Production config asset). See `winwithwords_sync_server/resources/certs/README.md`.

> **Security Warning:** Do **not** deploy Skillz's public example certificate (`CN=Skillz`) to Skillz Sandbox or Production.

## Local Build & Spock Unit Tests (Windows PowerShell)
Set `GRADLE_USER_HOME` to a drive with sufficient free disk space if `C:` is low on space:
```powershell
$env:JAVA_HOME = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f2\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK'
$env:GRADLE_USER_HOME = 'd:\GitReops\WinWithWords\Library\SyncServerGradleCache'
cd Server\WinWithWordsSyncServer
.\gradlew.bat --no-daemon clean test build
```
*(Append `--offline` when dependencies are already cached.)*

## Run Server Locally (TLS TCP Port `10140`, Metrics Port `10142`)
```powershell
$env:JAVA_HOME = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f2\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK'
$scriptsDir = 'd:\GitReops\WinWithWords\Server\WinWithWordsSyncServer\winwithwords_sync_server\build\scripts\'
New-Item -ItemType Directory -Path $scriptsDir -Force | Out-Null
$env:scriptsPath = $scriptsDir
cd Server\WinWithWordsSyncServer\winwithwords_sync_server
& "$env:JAVA_HOME\bin\java.exe" -jar build\libs\winwithwords_sync_server.jar
```

## Build & Test Linux AMD64 Docker Container (Phase G Prep)
Once Docker Desktop is installed and running (Linux containers / WSL 2 backend):
```powershell
cd Server\WinWithWordsSyncServer
.\package-docker.ps1 -Offline
```
*(For local container smoke testing with a dev certificate only, pass `-AllowDevCertificate`.)*

Run the built container locally and verify startup, TLS port `10140`, and Prometheus metrics port `10142`:
```powershell
docker run --rm --name www-sync-test -p 10140:10140 -p 10142:10142 winwithwords_sync_server
```
In a second terminal:
```powershell
curl http://127.0.0.1:10142/metrics
```
You should see Prometheus counters including `games_started_counter` and `scheduled_tasks_gauge`.

## Custom Protocol Opcodes (Skillz Reserves `0..12`)
- **Opcode `13` (`ClientEvent`):** Client → Server (`PlayerConnected`, `PlayerReady`, `AnswerSubmitted`)
- **Opcode `14` (`ServerEvent`):** Server → Client (`MatchStarted`, `QuestionStarted` without `correctAnswerIndex`, `QuestionCompleted`, `ScoreUpdated`, `PlayerDisconnected`, `PlayerReconnected`, `MatchCompleted`, `MatchTerminated`)
- Native Skillz opcodes used directly: `0` (`Connect`), `1` (`MatchSuccess`), `3` (`KeepAlive`), `9` (`Abort`), `11` (`MatchOver`).
