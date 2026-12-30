# API checks (manual, Windows PowerShell)

Run the API first. These commands use a new disposable student account and keep tokens in variables instead of printing them. Do not commit real credentials or tokens.

```powershell
$base = "https://localhost:7043"
$email = "student-" + [Guid]::NewGuid().ToString("N").Substring(0,8) + "@example.test"
$password = "Lab-" + [Guid]::NewGuid().ToString("N")
$body = @{ fullName = "Lab Student"; email = $email; password = $password } | ConvertTo-Json
Invoke-RestMethod -Method Post -Uri "$base/api/auth/register" -ContentType "application/json" -Body $body
# Expected HTTP 201.

$login = @{ email = $email; password = $password } | ConvertTo-Json
$auth = Invoke-RestMethod -Method Post -Uri "$base/api/auth/login" -ContentType "application/json" -Body $login
$headers = @{ Authorization = "Bearer " + $auth.accessToken }
Invoke-RestMethod -Uri "$base/api/profile/me" -Headers $headers
# Expected 200, role Student, no hashes.
```

Try duplicate registration with the same body (409), an invalid password (<12 characters, 400), wrong credentials (401), and profile without an Authorization header (401).

Rotate the refresh token and verify reuse revokes the session:

```powershell
$oldRefresh = $auth.refreshToken
$refreshBody = @{ refreshToken = $oldRefresh } | ConvertTo-Json
$rotated = Invoke-RestMethod -Method Post -Uri "$base/api/auth/refresh" -ContentType "application/json" -Body $refreshBody
if ($rotated.refreshToken -eq $oldRefresh) { throw "Token was not rotated" }
# Reuse the old refresh token: expected HTTP 401.
Invoke-RestMethod -Method Post -Uri "$base/api/auth/refresh" -ContentType "application/json" -Body $refreshBody
# New refresh token should now also be rejected (session revoked).
$newRefreshBody = @{ refreshToken = $rotated.refreshToken } | ConvertTo-Json
Invoke-RestMethod -Method Post -Uri "$base/api/auth/refresh" -ContentType "application/json" -Body $newRefreshBody
```

In PowerShell, expected error responses are shown as errors; run the remaining steps separately if the shell stops.

Verify logout with a fresh sign-in:

```powershell
$auth = Invoke-RestMethod -Method Post -Uri "$base/api/auth/login" -ContentType "application/json" -Body $login
$logoutBody = @{ refreshToken = $auth.refreshToken } | ConvertTo-Json
Invoke-RestMethod -Method Post -Uri "$base/api/auth/logout" -ContentType "application/json" -Body $logoutBody
# Expected 204. Refresh using the same token must respond 401.
Invoke-RestMethod -Method Post -Uri "$base/api/auth/refresh" -ContentType "application/json" -Body $logoutBody
```

After sign-in, wait at least 65 seconds in Development before calling the profile endpoint with its original JWT. Expected 401. On the MAUI app, profile automatically uses the rotated token without another login when the refresh token is valid.
