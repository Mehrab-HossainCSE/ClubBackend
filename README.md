# ClubManagement API (.NET 8, Dapper)

## Run locally

`appsettings.json` and `appsettings.Development.json` are not in git because they hold passwords and keys.
In `ClubManagement.Api`, copy `appsettings.example.json` and `appsettings.Development.example.json` to those names
and fill in the values, including `StockReconciliation:AuthorizationPassword`. The secrets can also be set with user secrets:

```bash
cd ClubManagement.Api
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=...;Database=CCCL_DB;User Id=...;Password=...;TrustServerCertificate=True;"
dotnet user-secrets set "Jwt:Key" "<random string, at least 32 characters>"
cd ..
dotnet run --project ClubManagement.Api --launch-profile http   # http://localhost:5230/swagger
```

On a server, use environment variables instead: `ConnectionStrings__DefaultConnection` and `Jwt__Key`.
The API accepts calls from any site (CORS allows every origin), so no front end address is configured.
The API refuses to start without a `Jwt:Key` of at least 32 characters.

## Authentication

`POST api/Auths/Authenticate`

```json
{ "UserName": "...", "Password": "...", "Module": "FrontOffice | BackOffice | CustomerDisplay" }
```

| Result | Status | Body |
|---|---|---|
| Signed in | 200 | `{ UserId, UserName, Module, AccessToken, ExpiresAt }` |
| Missing field / unknown module | 400 | `{ Succeeded:false, HasError:true, Messages:[...] }` |
| Wrong username or password | 401 | same shape |
| No permission for the module | 403 | same shape |

Module rules come from the legacy WinForms application:

| Module | Who may sign in | Legacy source |
|---|---|---|
| Front Office | Active waiter: `WaiterSetup.LogInName` + `Password`, `IsActive = 'Y'` | `LogInUI` / `WaiterRepositories.IsWaiterValid` |
| Back Office | `UsersSM.userid` + legacy MD5 password, `up02 = 1` | `BackOfficeLogin` |
| Customer Display | Any valid UsersSM user or active waiter | No login in legacy (agreed) |

The token carries a `module` claim and is valid for 480 minutes (`Jwt:AccessTokenValidityInMinutes`).
Each module's controllers use `[Authorize(Policy = AppModules.<Module>)]`, so a token issued for one
module gets 403 on another module's endpoints. Every endpoint requires a signed-in user unless it is
marked `[AllowAnonymous]`.

The web login does not use the legacy `Conference` single-session table yet (agreed).
