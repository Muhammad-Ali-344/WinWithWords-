# Server TLS Certificates (Not Committed to Git)

Private keys (`*.key`) and certificates (`*.crt`) are intentionally excluded via `.gitignore`.

## Local Development Only (Phase F)
Copy Skillz's official public example dev cert from your local gitignored `ThirdPartyPackages/skillz-example-sync-server/example_sync_server/resources/certs/`:
- `Sync.crt`
- `Sync.key`

## Sandbox / Production Deployment (Phase G)
Generate a fresh 4096-bit RSA certificate outside Git before building the Docker archive:
```bash
openssl req -new -newkey rsa:4096 -x509 -sha256 -days 1000 -nodes -out Sync.crt -keyout Sync.key
```
Then extract the public key hex string from `Sync.crt` and configure `TargetHost` (Common Name) + `PinnedPublicKeyHex` in Unity's `MatchBootstrap` (keep Sandbox and Production certificates strictly separate).
