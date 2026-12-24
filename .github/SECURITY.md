# Security Policy

## Reporting a Vulnerability

Please **do not** report security vulnerabilities through public GitHub issues.

Use [GitHub Private Vulnerability Reporting](https://github.com/Abdulhadialayoub/myscrummaster/security/advisories/new) to submit a confidential report with steps to reproduce and potential impact. We will acknowledge reports promptly and coordinate a fix before public disclosure.

## Security Architecture

MyScrumMaster is built with privacy-first defaults for engineering teams:

- **Read-Only Git Metadata:** `MSM.CLI` only inspects local branch names, file paths, `+/-` line counts, and diff hunk symbol headers. Source code contents are never uploaded to the server.
- **Hashed Personal Access Tokens:** CLI/MCP tokens (`msm_pat_...`) are shown once at creation and stored strictly as **SHA-256** hashes.
- **Encrypted Secrets at Rest:** 2FA TOTP secrets and per-project Azure DevOps PATs are encrypted with **AES-256-GCM**.
- **Encrypted Messages at Rest:** The text of team chat messages and task notes is encrypted in the database with **AES-256-GCM**. This is not end-to-end encryption: the server holds the key, so whoever runs the server can read them. Names, times, and the rest of the plan are not encrypted.
- **Encrypted Tokens on Developer PCs:** On Windows, `msm` and `msm-tray` encrypt saved tokens with DPAPI for the current Windows account. Programs running as the same user can still read them, so revoke the token in the dashboard if the computer is compromised. On other systems the file is readable only by its owner.
- **Tray Updates:** `msm-tray` downloads new versions only from the server it is signed in to, only over HTTPS, and installs them only after a click. The SHA-256 check finds damaged downloads. The programs are not code-signed, so whoever controls the server decides what is installed.
- **TOTP Replay Protection:** Used 2FA codes are rejected within their validity window to prevent replay attacks.
- **SSRF Protection:** Outbound Azure DevOps and integration URLs are validated against private/loopback IP ranges and non-HTTP(S) schemes.
- **Per-Project RBAC & Anti-Spoofing:** User identity is always resolved server-side from verified `ClaimsPrincipal` claims (JWT or PAT), with project-scoped role enforcement and constant-time webhook secret verification.
