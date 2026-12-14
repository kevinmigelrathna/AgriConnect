# AgriConnect Development Demo Accounts

These accounts are seeded automatically by `AgriConnect AdminService` when it starts with
`ASPNETCORE_ENVIRONMENT=Development`. The seeder runs after the Admin database migrations.

| Role | Email | Password |
|---|---|---|
| Admin | admin@agriconnect.lk | Admin@123 |
| Farmer | agri-demo-farmer@example.test | AgriDemo@2026 |
| Agriculture Officer | agri-demo-officer@example.test | AgriDemo@2026 |
| Supplier | agri-demo-supplier@example.test | AgriDemo@2026 |

## Running on another developer's laptop

1. Clone or pull the latest AgriConnect repository.
2. Open `AgriConnect.slnx` in Visual Studio and select the **AgriConnect - all services** launch profile.
3. Press **F5**. No keys, environment variables or setup script are required; the services generate shared development keys automatically on first run.
4. AdminService applies its EF Core migrations and creates or refreshes the reserved demo users while the other projects start.
5. Accept the development certificate prompt the first time the browser opens the main or supplier portal.

The Supplier account signs in through the separate Supplier Web portal at https://localhost:7021. Farmer, Officer and Admin accounts sign in through the main AgriConnect Web application at https://localhost:6001.

## Important notes

- These are local development/test credentials only. Demo-user seeding is disabled outside the Development environment.
- Passwords are stored as BCrypt hashes in the Admin database; plaintext passwords are not stored in the database.
- The demo seeder is idempotent: it reuses the reserved demo emails rather than inserting duplicate users. It resets those reserved demo accounts to the documented password and active/approved state whenever AdminService starts in Development.
- The demo accounts are central identity records. The Farmer and Officer APIs maintain separate role-profile records; if a workflow requires a profile to exist before use, that profile may still need to be created through the relevant API/UI registration flow. Seeding a login does not automatically populate workflow data in every service database.
- Change or remove these credentials before any production deployment. Never expose real user credentials in source control.
