# Security Policy — MultiplayerPlus-VoiceChat

## Verifying Official Downloads
Only download precompiled releases from the official GitHub repository:
https://github.com/Vortex85190/MultiplayerPlus-VoiceChat/releases

Every official release includes a `SHA256SUMS.txt` file. On Windows PowerShell you can verify any downloaded `.zip` before installing:
```powershell
Get-FileHash .\MultiplayerPlus-VoiceChat-BS1.40.8.zip -Algorithm SHA256
```
Compare the hash with the matching line in `SHA256SUMS.txt`. Do **not** install repackaged DLLs from unknown sources.

## Built-In Privacy & Isolation Guarantees
- **No external servers or telemetry:** Audio travels exclusively through Beat Saber's active multiplayer session (`MessageType 101`). No HTTP requests, analytics, or external sockets exist.
- **Physical microphone cutoff:** Microphone capture stops (`Microphone.End`) whenever you are outside a multiplayer lobby (unless you explicitly enable the local mic test), self-muted, or disable the mod.
- **Buffer wiping:** All capture, encode, decode, plaintext, and playback buffers are zeroed on mute, PTT release, packet processing, and session disconnect.
- **Optional E2EE (`MPP_VC2`):** Setting a shared room code enables AES-256-CBC + HMAC-SHA256 (PBKDF2-SHA256 100k iterations, random 16-byte IV per frame, sender/sequence/sample-rate AAD, strict anti-downgrade). Codes remain strictly in memory.
- **Zero raw userId storage:** Per-player settings are written only when modified and keyed by truncated SHA-256 hashes.

## Reporting a Vulnerability
Please open a private security advisory on GitHub (Security -> Advisories) or contact `@Vortex85190` before publishing details publicly.
