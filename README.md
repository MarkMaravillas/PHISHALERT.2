Here's the improved `README.md` file incorporating the new content while maintaining the existing structure and information:

# PhishAlert

PhishAlert is a security-focused application built on WinForms using the .NET Framework 4.7.2. This README provides an overview of the application, its features, and instructions for setup, usage, and contribution.

## Table of Contents

- [Overview](#overview)
- [System Guide — Login, Signup, and Security Measures](#system-guide--login-signup-and-security-measures)
  - [Overview](#overview-1)
  - [Prerequisites](#prerequisites)
  - [Sign Up (Email/password)](#sign-up-emailpassword)
  - [Sign Up / Link with Google](#sign-up--link-with-google)
  - [Login Flow with Password + OTP (Step-by-step)](#login-flow-with-password--otp-step-by-step)
  - [Google Sign-In + OTP (Step-by-step)](#google-sign-in--otp-step-by-step)
  - [Security Measures (what to showcase)](#security-measures-what-to-showcase)
  - [Manual Test Cases (Checklist)](#manual-test-cases-checklist)
  - [Troubleshooting & Verification SQL](#troubleshooting--verification-sql)
  - [Admin Notes](#admin-notes)
- [Contact / Contribution](#contact--contribution)

## Overview

- App: `PhishAlert` (WinForms, .NET Framework 4.7.2)
- Auth methods: Email/Password + OTP, Google OAuth + OTP
- DB: LocalDB `PhishAlertDB` (`Users` table)

---

## System Guide — Login, Signup, and Security Measures

This section documents step-by-step flows and testing instructions for the PhishAlert login and sign-up features, including OTP verification and Google sign-in. Add this to `README.md` so developers and testers can quickly validate authentication behavior.

### Overview

- App: `PhishAlert` (WinForms, .NET Framework 4.7.2)
- Auth methods: Email/Password + OTP, Google OAuth + OTP
- DB: LocalDB `PhishAlertDB` (`Users` table)

---

### Prerequisites

1. Ensure LocalDB is installed and running.
2. Open solution in Visual Studio 2022 targeting `.NET Framework 4.7.2`.
3. Confirm `App.config` or Windows Credential Manager has Google OAuth credentials if testing Google sign-in.
4. SMTP credentials for OTP emails configured via `CredentialVault`.

---

### Sign Up (Email/password)

1. Open the app and click `Sign Up`.
2. Fill `Username`, `Email`, and `Password` and submit.
3. The app will:
   - Create a `Users` row with a hashed `PasswordHash` (bcrypt).
   - Send a verification OTP if implemented in registration flow.
4. Verify email (if flow requires), then sign in using credentials.

Expected: New user has non-NULL `PasswordHash` in DB.

---

### Sign Up / Link with Google

1. Click `Sign in with Google`.
2. Complete Google OAuth flow in browser.
3. App generates an OTP and emails it to the Google account email.
4. After OTP verification, the app either links to an existing user (by email) or inserts a new `Users` row with `PasswordHash = NULL`, `IsGoogleAccount = 1` and stores `GoogleRefreshToken`.

Note: Google-created accounts intentionally have `PasswordHash = NULL` — password login must detect this and direct users to Google sign-in or password recovery.

---

### Login Flow with Password + OTP (Step-by-step)

1. Enter `Username` or `Email` and `Password` on the login form.
2. App queries `Users`:

SELECT PasswordHash, Email, IsGoogleAccount FROM Users WHERE Username = @identifier OR Email = @identifier;

3. If no row is returned: show "Invalid credentials" and increment throttle.
4. If `PasswordHash` is NULL: show message "This account does not have a local password. Use Google sign-in or reset your password." Do NOT call `GetString` on a NULL column.
5. If `PasswordHash` is present and bcrypt verifies the password:
   - Generate OTP with `GenerateOTP()` (6 digits) and expiry (5 minutes).
   - Send OTP using `SendOTPEmail(email, otp)` (uses SMTP credentials).
   - Show `OtpVerificationForm` and require correct OTP within expiry.
   - On OTP success: finalize login, reset throttles, navigate to dashboard; log via `SecurityAuditLogger.LogLoginSuccess(identifier, "Password+OTP")`.
6. If OTP send or verification fails: treat as failed login attempt and increment throttling.

---

### Google Sign-In + OTP (Step-by-step)

1. Click `Sign in with Google`.
2. Complete the Google OAuth flow (app uses local `HttpListener` on `http://127.0.0.1:8080/callback`).
3. App exchanges code for tokens, extracts email and refresh token, then sends OTP to the Google email and requires OTP entry.
4. On OTP success, link or create `Users` row and store `GoogleRefreshToken`.

---

### Security Measures (what to showcase)

- Passwords hashed with `bcrypt` (no plaintext storage).
- OTPs are one-time, expire after 5 minutes.
- Throttling: `MAX_LOGIN_ATTEMPTS` and cooldown `COOLDOWN_MINUTES`.
- Google refresh tokens encrypted/stored with DPAPI via `TokenStorageService`.
- Audit logging: `SecurityAuditLogger` writes events for successes, failures, OTP events, and credential access.

---

### Manual Test Cases (Checklist)

1. Register local account -> ensure `PasswordHash` is NOT NULL.
2. Login local account -> receive OTP -> verify -> access dashboard.
3. Attempt login with wrong password -> throttle counter increments.
4. Create Google account sign-in -> check `PasswordHash` is NULL and `IsGoogleAccount = 1`.
5. Attempt password login for Google-only account -> receive user-friendly message and no crash.
6. Simulate SMTP failure (bad credentials) -> OTP send failure handled gracefully.

---

### Troubleshooting & Verification SQL

- Find a user row:

SELECT UserId, Username, Email, PasswordHash IS NOT NULL AS HasPassword, IsGoogleAccount FROM Users WHERE Email = 'user@example.com';

- Check OTP-related logs in the app debug output; audit events are also sent to Windows Event Log under source `PhishAlert Security` when available.

---

### Admin Notes

- `Program.InitializeDatabase()` auto-creates or migrations the `Users` table; confirm schema if tests fail.
- To reset tokens during development: delete `tokens.dat` located at `%LocalAppData%\PhishAlert\tokens.dat`.

---

### Contact / Contribution

If you want this guide expanded into a dedicated `CONTRIBUTING.md` section (developer testing checklist, required environment variables, and CI steps), add a comment or open a PR.

This revised README maintains the original structure while integrating the new content seamlessly, ensuring clarity and coherence for developers and testers.