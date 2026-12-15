# AgriConnect

Service-Oriented Agricultural Management System built with ASP.NET Core 10, EF Core and SQL Server LocalDB.

## Run it in Visual Studio

### Prerequisites

- Windows 10 or 11.
- Visual Studio 2026, or Visual Studio 2022 17.13 or later.
- The **ASP.NET and web development** workload, which also installs the .NET 10 SDK and SQL Server Express LocalDB.
- No environment variables, scripts, or manual database setup are required for local development.

### Start the whole system

1. Open `AgriConnect.slnx` in Visual Studio.
2. Select **AgriConnect - all services** in the launch-profile dropdown on the toolbar.
3. Press **F5**.

Visual Studio starts all six projects with their HTTPS launch profiles:

| Project | URL | Purpose |
|---|---|---|
| AgriConnect.AdminService | https://localhost:7289 | Identity, regions, users, audit log |
| Farmer.API | https://localhost:5001 | Farmer profiles, crops, supply requests, orders |
| Officer.API | https://localhost:5003 | Officer verification, cases, recommendations |
| SupplierService | https://localhost:7253 | Supplier inventory, quotations, deliveries |
| AgriConnect.Web | https://localhost:6001 | Main portal for Admin, Farmer and Officer |
| AgriConnect Supplier Web | https://localhost:7021 | Separate supplier portal |

The two web applications open in the browser. The four APIs start without opening tabs; their Scalar API documentation is available at `/scalar/v1` (Supplier uses `/scalar`).

On first start the applications:

- apply or create their LocalDB databases automatically in Development;
- seed the administrator and reserved demo accounts in `AgriConnectAdminDb`;
- generate shared development signing keys for the services.

Sign-in details are in [DEMO-ACCOUNTS.md](DEMO-ACCOUNTS.md).

### If the multi-project profile is not in the dropdown

Multi-project launch profiles are a Visual Studio feature that may need to be enabled:

1. Open **Tools > Options > Preview Features**.
2. Enable **Multi-Project Launch Profiles** (Visual Studio 2022: **Environment > Preview Features**).
3. Reopen the solution.

As a fallback, right-click the solution, choose **Configure Startup Projects**, select **Multiple startup projects**, and set all six projects to **Start** using the `https` profile. The order is not critical: the web applications only call the APIs when a page is requested or a user signs in.

## Zero-configuration development

### Signing keys

No signing key is stored in the repository. In Development, each service checks for keys in this order:

1. Environment variables such as `Jwt__Key` and `ServiceAuthentication__FarmerToOfficerKey`.
2. User secrets, if configured.
3. `%LOCALAPPDATA%\AgriConnect\dev-keys.json`.

The first service to start creates the key file with cryptographically random 32-byte keys. Every other service on the same Windows account reads the same file, so tokens issued by AdminService validate across all APIs. The file is outside the repository and is never committed.

To rotate development keys, close the applications, delete `%LOCALAPPDATA%\AgriConnect\dev-keys.json`, and start them again. Existing tokens and sessions become invalid.

`setup-dev.ps1` remains available as an optional override for developers who prefer user-scoped environment variables (for example, on a build agent). It is not required for Visual Studio.

### HTTPS certificates

The API-to-API and web-to-API clients use the normal certificate chain by default. In Development only, they additionally accept a certificate named `localhost` when the destination is a loopback address. This keeps service-to-service calls working on a fresh machine before the ASP.NET Core development certificate has been trusted.

The browser still needs to trust the development certificate the first time it opens `https://localhost:6001` or `https://localhost:7021`. Accept the Visual Studio certificate prompt, or run:

```powershell
dotnet dev-certs https --trust
```

If you choose not to trust it, use the browser's advanced option to continue to localhost. The server-to-server calls do not depend on the browser decision.

### Databases

All services use SQL Server LocalDB (`(localdb)\MSSQLLocalDB`):

- `AgriConnectAdminDb` — EF Core migrations plus seeding.
- `AgriConnect_FarmerApi` — created with `EnsureCreated`.
- `AgriConnect_OfficerApi` — created with `EnsureCreated`.
- `AgriConnect_SupplierDB` — EF Core migrations.

Database creation and demo seeding are Development-only. Outside Development, configure connection strings explicitly, set `Jwt__Key`, and provide `Bootstrap:AdminPassword` for the first administrator.

## Troubleshooting

### "Database ... already exists" at startup

This can happen when an older LocalDB database with the same name exists but the current Windows account cannot open it. EF's existence check fails, then `CREATE DATABASE` collides with the name.

If the old data is disposable, close the applications and remove the stale databases from `(localdb)\MSSQLLocalDB`:

```sql
USE master;
DECLARE @sql nvarchar(max) = N'';
SELECT @sql = @sql + N'ALTER DATABASE ' + QUOTENAME(name) +
    N' SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE ' + QUOTENAME(name) + N';'
FROM sys.databases
WHERE name LIKE N'AgriConnect%' AND database_id > 4;
IF @sql <> N'' EXEC sp_executesql @sql;
```

**This deletes all AgriConnect test data.** Alternatively, point the affected connection string at a new database name for that service.

### LocalDB is not installed

Install the **ASP.NET and web development** workload in the Visual Studio Installer, or install SQL Server Express LocalDB separately. Confirm it with:

```powershell
sqllocaldb info MSSQLLocalDB
```

### A port is already in use

Stop the previous debug session, or check which process owns the port:

```powershell
Get-NetTCPConnection -LocalPort 7289,5001,5003,7253,6001,7021 -State Listen
```

## Repository layout

```text
AgriConnect.slnx                  Root solution (start here)
AgriConnect.slnLaunch             Shared "all services" launch profile
AgriConnect Admin/                AdminService
AgriConnect Farmer/               Farmer.API
AgriConnect Officer/              Officer.API
AgriConnect Supplier/             SupplierService
AgriConnect Web/                  Main MVC portal
AgriConnect Supplier Web/         Supplier MVC portal
Shared/AgriConnect.DevSupport/    Development key store and HTTPS helpers
```

Each service also has its own single-project solution for focused work. Use the root solution for full-system runs.

## Security notes

- Development key generation and localhost certificate tolerance are disabled outside the Development environment.
- No production secret or signing key is stored in source control.
- Demo accounts and their passwords are Development-only and must never be used in a deployed environment.
- Do not commit `%LOCALAPPDATA%\AgriConnect\dev-keys.json`; it is outside the repository by design.
