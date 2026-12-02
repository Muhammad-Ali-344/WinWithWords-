param(
    [string]$ImageName = "winwithwords_sync_server",
    [string]$JavaHome = "C:\Program Files\Unity\Hub\Editor\2022.3.62f2\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK",
    [switch]$AllowDevCertificate,
    [switch]$Offline
)

$ErrorActionPreference = 'Stop'

$ServerRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$ModuleDir = Join-Path $ServerRoot "winwithwords_sync_server"
$CertsDir = Join-Path $ModuleDir "resources\certs"
$CertPath = Join-Path $CertsDir "Sync.crt"
$KeyPath = Join-Path $CertsDir "Sync.key"
$RepoRoot = Resolve-Path (Join-Path $ServerRoot "..\..")
$GradleCache = Join-Path $RepoRoot "Library\SyncServerGradleCache"

Write-Host "=== Win With Words Sync Server Docker Packaging ===" -ForegroundColor Cyan

# 1. Verify Docker CLI & Daemon
$dockerCmd = Get-Command docker -ErrorAction SilentlyContinue
if (-not $dockerCmd) {
    Write-Error "Docker is NOT installed or not in PATH. Download Docker Desktop for Windows from: https://www.docker.com/products/docker-desktop/"
}
& docker info *> $null
if ($LASTEXITCODE -ne 0) {
    Write-Error "Docker daemon is not running. Start Docker Desktop (Linux containers / WSL 2 engine) and retry."
}

# 2. Verify TLS certificates exist (never committed to Git)
if (-not (Test-Path $CertPath) -or -not (Test-Path $KeyPath)) {
    Write-Error @"
Missing TLS certificate/key pair:
  $CertPath
  $KeyPath
Generate a fresh private key & self-signed certificate outside Git before building:
  openssl req -new -newkey rsa:4096 -x509 -sha256 -days 1000 -nodes -out "$CertPath" -keyout "$KeyPath"
See $CertsDir\README.md for details.
"@
}

# Warn/block if using Skillz's public example certificate unless explicitly allowed for local testing
$certText = Get-Content $CertPath -Raw
if ($certText -match 'MIIDXTCCAkWgAwIBAgIJALa') {
    if (-not $AllowDevCertificate) {
        Write-Error "Detected Skillz public example dev certificate in $CertPath. Rotate to a private RSA-4096 certificate before Skillz Sandbox/Production packaging, or pass -AllowDevCertificate for local container smoke testing only."
    } else {
        Write-Warning "Packaging with LOCAL DEV certificate (-AllowDevCertificate). Do NOT upload this image to Skillz Sandbox or Production."
    }
}

# 3. Verify Java 11
if (-not (Test-Path (Join-Path $JavaHome "bin\java.exe"))) {
    if ($env:JAVA_HOME -and (Test-Path (Join-Path $env:JAVA_HOME "bin\java.exe"))) {
        $JavaHome = $env:JAVA_HOME
    } else {
        Write-Error "Java 11 not found at $JavaHome. Pass -JavaHome <path-to-jdk-11>."
    }
}

$env:JAVA_HOME = $JavaHome
$env:GRADLE_USER_HOME = $GradleCache
$env:PATH = "$JavaHome\bin;$env:PATH"

# 4. Run Spock unit tests and build fat JAR
Push-Location $ServerRoot
try {
    $gradleArgs = @("--no-daemon", "clean", "test", "jar")
    if ($Offline) { $gradleArgs += "--offline" }
    Write-Host "Running: .\gradlew.bat $($gradleArgs -join ' ')"
    & .\gradlew.bat @gradleArgs
    if ($LASTEXITCODE -ne 0) {
        Write-Error "Gradle test/jar build failed (exit $LASTEXITCODE)."
    }
} finally {
    Pop-Location
}

$JarPath = Join-Path $ModuleDir "build\libs\winwithwords_sync_server.jar"
if (-not (Test-Path $JarPath)) {
    Write-Error "Expected fat JAR not found at $JarPath"
}

# 5. Stage Docker build context (with LF line endings for healthcheck.sh)
$DockerDir = Join-Path $ModuleDir "build\docker"
$StageDir = Join-Path $DockerDir "source"
if (Test-Path $DockerDir) { Remove-Item $DockerDir -Recurse -Force }
New-Item -ItemType Directory -Path $StageDir -Force | Out-Null

Copy-Item $JarPath (Join-Path $StageDir "server.jar") -Force
Copy-Item (Join-Path $ServerRoot "Dockerfile") (Join-Path $StageDir "Dockerfile") -Force

$hcText = (Get-Content (Join-Path $ServerRoot "healthcheck.sh") -Raw) -replace "`r`n", "`n"
[System.IO.File]::WriteAllText((Join-Path $StageDir "healthcheck.sh"), $hcText, (New-Object System.Text.UTF8Encoding($false)))

# 6. Build linux/amd64 image and save .tar archive
$DateStamp = Get-Date -Format "MM.dd.yyyy"
$TarPath = Join-Path $DockerDir "${ImageName}_${DateStamp}.tar"
$TarGzPath = "${TarPath}.gz"

Push-Location $StageDir
try {
    Write-Host "Building Linux AMD64 Docker image '$ImageName'..."
    & docker build --platform linux/amd64 -t $ImageName .
    if ($LASTEXITCODE -ne 0) { Write-Error "docker build failed." }

    Write-Host "Exporting Docker image archive to $TarPath..."
    & docker save -o $TarPath $ImageName
    if ($LASTEXITCODE -ne 0) { Write-Error "docker save failed." }
} finally {
    Pop-Location
}

# Clean staging folder
Remove-Item $StageDir -Recurse -Force

# Optional gzip compression into .tar.gz for Skillz upload
$gzipCmd = Get-Command gzip -ErrorAction SilentlyContinue
if ($gzipCmd) {
    & gzip -f -k $TarPath
    Write-Host "Created compressed archive: $TarGzPath" -ForegroundColor Green
} else {
    Write-Host "Created Docker archive: $TarPath" -ForegroundColor Green
    Write-Host "Tip: Compress to .tar.gz before uploading if requested by Skillz Console (e.g. via tar/gzip/7z)."
}

Write-Host ""
Write-Host "Local container smoke-test command:" -ForegroundColor Yellow
Write-Host "  docker run --rm --name www-sync-test -p 10140:10140 -p 10142:10142 $ImageName"
Write-Host "Then verify Prometheus metrics:" -ForegroundColor Yellow
Write-Host "  curl http://127.0.0.1:10142/metrics"
