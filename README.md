# SecureDeviceHub — Lab 1: Secure Mobile Authentication

A separate .NET 10 solution implementing the Stage 1 MAUI lab, plus the real ASP.NET Core and SQL Server backend.

## Solution projects

| Project | Purpose |
| --- | --- |
| `SecureDeviceHub.MAUI` | Android app (.NET MAUI 10), MVVM, SecureStorage and HttpClientFactory |
| `SecureDeviceHub.Api` | Registration, login, JWT, refresh-token rotation/revocation, authenticated profile and EF Core SQL Server |
| `SecureDeviceHub.Tests` | xUnit tests for token and password handling and the platform-independent HTTP refresh handler |

## 1. Prerequisites

- Visual Studio 2026 with the .NET MAUI workload, .NET 10 SDK, Android SDK and an emulator or USB-connected test Android phone.
- SQL Server LocalDB on Windows (default development configuration), or another SQL Server instance.
- Git, PowerShell, Android platform tools (adb).

Open `SecureDeviceHub.sln` in Visual Studio. Keep the API running while launching the MAUI project.

## 2. Configure and start the API (Windows PowerShell)

Run from the repository root:

```powershell
$bytes = New-Object byte[] 32
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($bytes)
$rng.Dispose()
$key = [Convert]::ToBase64String($bytes)
dotnet user-secrets set "Jwt:SigningKey" $key --project SecureDeviceHub.Api
Remove-Variable key,bytes
dotnet dev-certs https --trust
dotnet run --project SecureDeviceHub.Api --launch-profile https
```

The API listens at `https://localhost:7043`. In development it creates the lab database and tables on first startup using EF Core `EnsureCreatedAsync`. This is a new database, not an ApexPost database. It does not require a seed user; use registration.

If LocalDB is not installed, install it with Visual Studio Installer or supply the connection string for your existing SQL Server through user secrets:

```powershell
# Replace the placeholder with your own connection string.
dotnet user-secrets set "ConnectionStrings:SecureDeviceHub" "<your SQL Server connection string>" --project SecureDeviceHub.Api
```

For a non-local SQL Server, use an encrypted connection with a valid certificate and a least-privileged database user. The provided LocalDB configuration is for local development only.

Verify in a second terminal:

```powershell
Invoke-RestMethod https://localhost:7043/health
```

Expected: `status = ok`. A production health/readiness endpoint should also check dependencies.

## 3. Connect Android to the local API over HTTPS

Android localhost is the Android device itself. Use adb reverse to forward the device's port to the Windows development machine:

```powershell
adb devices
adb reverse tcp:7043 tcp:7043
```

If adb is not on PATH, use the Android SDK's platform-tools directory or Visual Studio's Android ADB command prompt. If multiple devices are connected use `adb -s <device-id> reverse tcp:7043 tcp:7043`.

The app is configured to use `https://localhost:7043/` in `MauiProgram.cs`, so the hostname must match the server certificate and the Android device must trust its issuer.

**Recommended for a disposable emulator:** use a local development CA (e.g. [mkcert](https://github.com/FiloSottile/mkcert), install from its official releases). This is an optional development-only step; it adds a locally trusted CA. Do not install the CA on a personal or production device unless you understand the implications. Never share its private key.

Stop the API and run these commands from the repo root:

```powershell
mkcert -install
$certPath = Join-Path $env:TEMP "securedevicehub-localhost.p12"
mkcert -pkcs12 -p12-file $certPath localhost 127.0.0.1 ::1
dotnet user-secrets set "Kestrel:Certificates:Default:Path" $certPath --project SecureDeviceHub.Api
# mkcert's local PKCS#12 export uses this default password.
dotnet user-secrets set "Kestrel:Certificates:Default:Password" "changeit" --project SecureDeviceHub.Api
$caRoot = mkcert -CAROOT
adb push (Join-Path $caRoot "rootCA.pem") /sdcard/Download/securedevicehub-ca.crt
dotnet run --project SecureDeviceHub.Api --launch-profile https
```

On the emulator, open Settings > Security (or Security & privacy) > Encryption & credentials > Install a certificate > CA certificate, then select the public CA certificate copied into Downloads. Menus may differ by Android version. The app's Android network configuration trusts user-installed CAs **only for debug builds**, and does not disable certificate validation. Do not import the root private key. Remove the lab CA from the emulator when finished.

If you already have a reachable API with a normally trusted HTTPS certificate, skip the CA and adb reverse steps, and edit `apiBaseUrl` in `SecureDeviceHub.MAUI/MauiProgram.cs` to its valid HTTPS URL.

## 4. Run the MAUI application

1. Open the solution, select `SecureDeviceHub.MAUI` as Startup Project.
2. Select your Android emulator or USB-connected lab device and Debug configuration.
3. Clean and build the project, then press F5. Leave the API running in the other terminal.
4. Register an account, log in and load profile. The role should be Student.

## 5. How the implementation maps to the PDF

```text
LoginPage.xaml
  -> LoginViewModel.LoginCommand
     -> IAuthenticationService.LoginAsync
        -> AuthApi (HttpClientFactory)
           -> POST /api/auth/login
              -> ASP.NET Core / SQL Server password verification
        -> TokenStorageService / SecureStorage

HomePage.xaml
  -> HomeViewModel.LoadProfileCommand
     -> AuthenticationService.GetProfileAsync
        -> ProtectedApi -> AuthTokenHandler -> GET /api/profile/me
        -> 401? Lock, call AuthApi /api/auth/refresh, store rotated tokens, retry once.
```

| Endpoint | Authentication | Expected result |
| --- | --- | --- |
| POST /api/auth/register | Public | 201; creates Student |
| POST /api/auth/login | Public | 200 with access and refresh tokens; invalid credentials 401 |
| POST /api/auth/refresh | Refresh token in JSON | 200 with rotated tokens; invalid/reused/revoked token 401 |
| GET /api/profile/me | Bearer JWT | 200 with ID, name, email, role; no token/expired token 401 |
| POST /api/auth/logout | Refresh token in JSON | 204; revokes the refresh session |

The MAUI application performs no password verification, role assignment or JWT signing. On login, both tokens are saved together in a single platform-encrypted SecureStorage entry. The public client has no bearer-token handler, so refresh cannot recursively refresh itself. A shared coordinator serializes refresh, login and logout, and only GET/HEAD requests are retried once. Server-side refresh sessions are locked during rotation and logout, and historical refresh-token hashes support reuse detection.

## 6. Testing and viva

Run the unit tests separately from the MAUI workload:

```powershell
dotnet test SecureDeviceHub.Tests/SecureDeviceHub.Tests.csproj
```

For API manual tests see [API-TESTS.md](API-TESTS.md). Use dummy credentials only and do not save actual bearer or refresh tokens in Git.

Manual UI checklist:

- [ ] Register a new account. Profile role is Student.
- [ ] Duplicate email fails.
- [ ] Password shorter than 12 characters fails.
- [ ] Invalid credentials stay on Login.
- [ ] Valid credentials navigate to Home and profile loads.
- [ ] Wait one minute (development JWT lifetime) and tap Load profile again. It should refresh silently and retry.
- [ ] Revoke a test refresh token via the API and wait for the access token to expire; the next profile load returns to Login.
- [ ] Logout returns to Login; the refresh session is revoked if the API was reachable.
- [ ] Close/reopen the app with a valid stored refresh token; profile is restored.

## Lab boundaries

- Development access tokens last 1 minute for easy testing; the normal configuration uses 5 minutes. Logout revokes the refresh session; an already-issued JWT remains valid until expiry.
- The backend uses SQL Server LocalDB and development-only database creation, not full EF migrations. For deployment, add reviewed migrations and configure secrets in a secret manager. Add account lockout, email verification, password reset, expired-session cleanup, audit monitoring and a production identity provider as appropriate.
- An offline logout removes local credentials even when the server cannot be reached; that remote refresh session remains valid until expiry or revocation.
- Android only; no iOS or Windows MAUI platform targets in this lab.
- This repository contains source and tests. The authoring environment did not contain the .NET or Android toolchain, so build, test execution, SQL Server setup and emulator/device verification still need to be performed in Visual Studio.

## References

Lab 1: Secure Mobile Authentication with .NET MAUI (provided guide); [mkcert development CA](https://github.com/FiloSottile/mkcert).
