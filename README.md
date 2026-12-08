# Awaaz App — Community-Based Environmental Engagement Platform

**Your Voice for a Greener, Healthier Community.**

## Project Overview

Awaaz App is a community-based environmental engagement platform for helping
people report environmental concerns, participate in local initiatives, and
work together toward a greener and healthier community.

The project is a single modular monolithic ASP.NET Core MVC application. It
includes Identity authentication, role-based authorization, plantation
events, attendance and evidence workflows, complaints, awareness campaigns,
notifications, certificates, protected storage, and free Leaflet/OpenStreetMap
maps.

See [docs/EXHIBITION_GUIDE.md](docs/EXHIBITION_GUIDE.md) for a truthful
step-by-step demonstration sequence and known limitations.
The complete Razor view checklist is in
[docs/RAZOR_VIEW_AUDIT.md](docs/RAZOR_VIEW_AUDIT.md).

## Local administrator setup

The application creates the `Admin`, `Organization`, and `Volunteer` roles
idempotently at startup. Public registration never creates an administrator.

To provision the initial administrator, configure these values using .NET User
Secrets or environment variables before starting the application:

```text
AwaazAdmin__Email=admin@example.com
AwaazAdmin__Password=<strong-secret-password>
```

Both values must be provided together. Existing administrator accounts are not
recreated or overwritten, and credentials must not be committed to source
control.

For local development, initialize the User Secrets store once and set the
values from PowerShell:

```powershell
dotnet user-secrets set "AwaazAdmin:Email" "admin@example.com" --project .\Awaaz.Web
dotnet user-secrets set "AwaazAdmin:Password" "<strong-secret-password>" --project .\Awaaz.Web
```

Verify configuration without displaying the values:

```powershell
dotnet user-secrets list --project .\Awaaz.Web
```

The application creates the roles and administrator during startup. The
password is stored in the per-user .NET User Secrets location, not in the
repository. Do not use real credentials in source files or command history
that is shared with others.

## Development demonstration data

The fictional exhibition dataset is disabled by default. It runs only when
the application environment is `Development` and the explicit
`AwaazDemo:Enabled` setting is true. Configure the passwords in User Secrets;
they are never stored in source control:

```powershell
dotnet user-secrets set "AwaazDemo:Enabled" "true" --project .\Awaaz.Web
dotnet user-secrets set "AwaazDemo:AdminPassword" "<strong-admin-password>" --project .\Awaaz.Web
dotnet user-secrets set "AwaazDemo:OrganizationPassword" "<strong-organization-password>" --project .\Awaaz.Web
dotnet user-secrets set "AwaazDemo:VolunteerPassword" "<strong-volunteer-password>" --project .\Awaaz.Web
```

On the next Development startup, the idempotent seeder creates fictional
demo accounts (`admin@awaaz.local`, `greenlahore@awaaz.local`,
`karachicoast@awaaz.local`, `demo@awaaz.local`,
`volunteer.two@awaaz.local`, and `volunteer.three@awaaz.local`), three events,
registrations, attendance, accepted and pending evidence, one eligible
certificate, reports, complaints, notifications, and English/Urdu campaigns.
It never runs in Production, deletes no users, and does not apply migrations.
The demonstration records use Pakistan coordinates and are clearly fictional.
The seeded certificate is backed by a generated protected PDF and the seeded
accepted evidence is a valid in-memory PNG written through the normal
protected storage interface.

Disable the seeder after setup with:

```powershell
dotnet user-secrets set "AwaazDemo:Enabled" "false" --project .\Awaaz.Web
```

## Technology Stack

- C#
- ASP.NET Core MVC
- Razor Views
- Entity Framework Core
- SQL Server
- ASP.NET Core Identity
- Role-Based Access Control (RBAC)
- Bootstrap 5
- HTML, CSS, and JavaScript
- Leaflet.js 1.9.4
- OpenStreetMap map tiles
- Azure services for future deployment

## Protected file storage

Local development uses the protected local provider by default. Uploaded
evidence, report photos, campaign covers, and generated certificates are
stored outside `wwwroot` under `Awaaz.Web/App_Data/Evidence`.

To use Azure Blob Storage, set the provider and secret through environment
variables, User Secrets, or a deployment secret store:

```text
Storage__Provider=AzureBlob
AzureBlobStorage__ConnectionString=<secret>
AzureBlobStorage__ContainerName=awaaz-protected
```

The Azure container is created as private by the application on startup.
Never commit the connection string or account keys. The container name is a
configuration value and should be lowercase and use letters, numbers, and
hyphens. Local storage remains the default when `Storage:Provider` is omitted
or set to `Local`.

## Free map setup

Map pages use Leaflet.js 1.9.4 from the stable unpkg CDN and the
OpenStreetMap standard tile service:
`https://tile.openstreetmap.org/{z}/{x}/{y}.png`. No Google account, billing
account, subscription, or API key is required.

The maps display visible OpenStreetMap attribution and load tiles only as the
user navigates; they do not bulk-download or prefetch tiles. OpenStreetMap
data is free to use, but its community-funded tile servers are capacity
limited. Follow the current [OSM Tile Usage Policy](https://operations.osmfoundation.org/policies/tiles/)
and do not claim unlimited free hosting. Student and non-commercial exhibition
use is supported when the policy, attribution, caching, and fair-use
requirements are followed.

The public map shows only approved upcoming events, while Admin maps retain
their existing authorization, filters, and privacy rules. Tile and data-load
errors are shown in the map interface.

## Azure production configuration

The application continues to use the existing EF Core SQL Server provider for
both local SQL Server and Azure SQL Database. For Azure hosting, provide the
production connection string through an environment variable or secret store,
not source control:

```text
ConnectionStrings__DefaultConnection=Server=tcp:<server>.database.windows.net,1433;Initial Catalog=<database>;User ID=<user>;Password=<secret>;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;
```

Production database migrations are not applied automatically at startup.
Review and back up the target database, then apply an approved migration from
a controlled deployment environment:

```powershell
dotnet ef database update --project .\Awaaz.Web --startup-project .\Awaaz.Web
```

Do not run this against production without confirming the target connection
string and migration plan.

### Azure Key Vault

Key Vault loading is opt-in. Enable it only in an Azure-hosted environment
with Managed Identity or another `DefaultAzureCredential`-supported identity:

```text
KeyVault__Enabled=true
KeyVault__VaultUri=https://<vault-name>.vault.azure.net/
```

The application fails at startup if Key Vault is enabled without a valid HTTPS
vault URI or if the configured identity cannot load the vault. Key Vault
secret names use `--` for configuration section separators, for example:

```text
ConnectionStrings--DefaultConnection
AzureBlobStorage--ConnectionString
```

Local development leaves Key Vault disabled and does not require Azure
credentials.

### Application Insights

Application Insights is also opt-in:

```text
Monitoring__ApplicationInsights__Enabled=true
Monitoring__ApplicationInsights__ConnectionString=<secret>
```

When enabled, the official ASP.NET Core telemetry provider is registered
through dependency injection. The application fails clearly if it is enabled
without a connection string. Do not log passwords, tokens, connection
strings, GPS coordinates, complaint content, or protected evidence details.

## GitHub Actions CI

The repository includes [`.github/workflows/ci.yml`](.github/workflows/ci.yml).
It runs on pushes to `main`, pull requests targeting `main`, and manual
workflow dispatches.

The workflow:

1. Sets up the .NET 10 SDK with NuGet caching.
2. Restores and builds `AwaazApp.sln` in Release configuration.
3. Detects and runs `*Test.csproj` and `*Tests.csproj` projects when they
   exist. The current solution has no automated test project, so CI reports
   that tests were skipped rather than claiming tests passed.
4. Publishes `Awaaz.Web` in Release mode and verifies the publish output.
5. Uploads the validated publish output as a workflow artifact.

Open the repository's **Actions** tab to view run logs, summaries, and the
release publish artifact. This phase does not configure GitHub secrets, deploy
to Azure, or create production infrastructure. Azure App Service deployment
will be handled in a separate phase.

No GitHub configuration is required for the CI workflow. Future deployment
workflows may use GitHub Actions Secrets or environment protection rules, but
no deployment secrets are needed or configured by this phase.

## Solution Structure

- `AwaazApp.sln` — solution file
- `Awaaz.Web` — the ASP.NET Core MVC web application
  - `Controllers` — MVC controllers
  - `Models` — view and domain model location
  - `Views` — Razor views
  - `wwwroot` — static assets
  - `Program.cs` — application startup and request pipeline
  - `appsettings.json` — application configuration
