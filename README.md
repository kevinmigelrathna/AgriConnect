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

On first start the applications apply or create their LocalDB databases, seed the administrator and reserved demo accounts, and generate shared development signing keys. Sign-in details are in [DEMO-ACCOUNTS.md](DEMO-ACCOUNTS.md).

## Zero-configuration development

No signing key is stored in the repository. In Development, each service checks environment variables, user secrets, and then `%LOCALAPPDATA%\AgriConnect\dev-keys.json`. The first service to start creates the per-user key file with cryptographically random keys. Every other service on the same Windows account reads the same file.

`setup-dev.ps1` remains available as an optional override for developers who prefer user-scoped environment variables. It is not required for Visual Studio.

### HTTPS certificates

In Development, service-to-service HTTP clients accept a certificate named `localhost` only for loopback destinations. The browser still needs to trust the development certificate. Run:

```powershell
dotnet dev-certs https --trust
```

### Databases

All services use SQL Server LocalDB (`(localdb)\MSSQLLocalDB`). Database creation and demo seeding are Development-only. Outside Development, configure connection strings explicitly, set `Jwt__Key`, and provide `Bootstrap:AdminPassword` for the first administrator.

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
