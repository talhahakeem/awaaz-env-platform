# Development Progress

## Completed

- [x] Initialized `AwaazApp.sln`
- [x] Created the `Awaaz.Web` ASP.NET Core MVC project
- [x] Added `Awaaz.Web` to the solution
- [x] Configured the project for the installed stable .NET 10 SDK
- [x] Verified the default MVC folders and startup/configuration files
- [x] Confirmed the initial project restores and builds successfully
- [x] Completed Phase 2 requirements, architecture, database, roles, and
  roadmap documentation
- [x] Completed Phase 3 Step 6: Applied the initial EF Core migration and
  verified the local SQL Server database
- [x] Completed Phase 4: Implemented Identity authentication and
  role-based authorization foundations
- [x] Completed Phase 5: Implemented functional role-based dashboards with
  database-backed statistics and scoped records
- [x] Completed Phase 6: Implemented plantation event management, approval,
  public listings, and volunteer registration
- [x] Completed Phase 7: Implemented GPS attendance check-in and protected
  photo evidence submission and review
- [x] Completed Phase 8: Implemented eligibility-based PDF certificate
  generation, protected downloads, and public verification
- [x] Completed Phase 9: Implemented volunteer noise and plantation issue
  reporting, protected photos, shared complaint history, Admin review,
  status updates, and manual referrals
- [x] Completed Phase 10: Added Leaflet/OpenStreetMap public event maps,
  Admin report maps with filters, dashboard location overview, and protected
  detail-page location maps
- [x] Completed Phase 11: Added Admin-managed environmental awareness
  campaigns with publication workflow, category/language filtering, Urdu
  RTL rendering, and protected optional cover images
- [x] Completed Phase 12: Added reusable in-app notifications, workflow
  integrations, unread navigation indicator, ownership-protected notification
  pages, and read-state actions
- [x] Completed Phase 13: Added selectable Local/Azure Blob protected storage
  providers with private-container configuration and startup validation
- [x] Completed Phase 14: Added optional Azure Key Vault configuration,
  optional Application Insights telemetry, production Azure SQL settings
  guidance, and startup validation
- [x] Completed Phase 15: Added GitHub Actions CI, Release publish
  validation, artifact upload, and repository secret/build-output exclusions
- [x] Prepared the local Windows prototype: verified SDK, SQL Server Express,
  EF migration state, Development configuration, public route startup, and
  User Secrets registration
- [x] Completed the first local prototype UI audit pass: replaced the default
  homepage with a data-backed environmental engagement landing page and
  responsive Awaaz visual styling
- [x] Completed the exhibition-readiness UI pass: unified public navigation,
  footer, authentication pages, dashboard card styling, empty states, and
  responsive brand tokens
- [x] Restored API-key-free Leaflet/OpenStreetMap maps with roadmap tiles,
  visible attribution, fullscreen and location controls, marker popups, and
  explicit data/tile error states
- [x] Added the exhibition demonstration guide with truthful workflow,
  security, SDG, setup, and limitation notes
- [x] Added role-aware dashboard action links for existing event, complaint,
  evidence, awareness, map, notification, and certificate workflows
- [x] Added an explicit Development-only idempotent demo seeder with fictional
  users, organizations, events, workflow records, protected evidence/PDF,
  complaints, notifications, and campaigns
- [x] Added an isolated .NET 10 test project with workflow rule coverage
- [x] Completed the Phase 3 audit of all 53 Razor views and corrected
  partial-view validation script ordering and event-details control flow

## Pending

- [ ] Obtain approval for the Phase 2 design
- [ ] Establish the modular monolith project organization and service patterns
- [ ] Add ASP.NET Core Identity and role-based access control
- [ ] Add Entity Framework Core and SQL Server configuration
- [ ] Define environmental reporting and engagement entities
- [ ] Implement application modules, dashboards, and workflows
- [x] Add API-key-free Leaflet/OpenStreetMap map functionality
- [ ] Prepare Azure deployment configuration
- [ ] Implement the remaining environmental engagement modules

### Phase 9 notes

- No database migration was required. Noise categories reuse the existing
  `NoiseCategories` table.
- The existing `PlantationIssue.Title` field is used for the four approved
  issue-category labels because the existing schema has no separate category
  column. This preserves the approved database schema without silently adding
  a migration.
- Authenticated end-to-end testing still requires suitable local test users,
  noise-category rows, and report records. Build and route-level checks are
  performed separately from those manual workflow checks.

### Phase 10 notes

- No database migration or package installation was required.
- Leaflet 1.9.4 is loaded only on map pages from the stable unpkg CDN.
- Standard OpenStreetMap tiles are loaded on demand with visible attribution;
  no tile prefetching, bulk download, API key, or billing account is used.
- Public map data contains only approved, upcoming plantation events.
- Admin map data is server-filtered and excludes invalid, missing, or
  zero-placeholder coordinates. Attendance coordinates and protected file
  storage keys are never included.
- Browser visual verification depends on internet access to the CDN and tile
  service; route and build checks do not substitute for responsive browser
  testing.

### Phase 11 notes

- Added the approved `AwarenessCampaigns` schema and generated
  `AddAwarenessCampaigns`; the migration was not applied to the database.
- Campaign statuses are Draft, Published, and Archived. Public queries and
  detail routes require Published status.
- Categories are limited to plantation/tree conservation, noise pollution
  awareness, environmental protection, community participation, and general
  environmental awareness.
- Urdu campaigns render with RTL direction and Urdu language metadata.
- Optional cover images reuse protected storage and existing image validation;
  storage keys and physical paths are never exposed.
- Authenticated campaign lifecycle testing and browser RTL/image verification
  remain manual.

### Phase 12 notes

- Reused the existing `InAppNotifications` table and configuration; no
  migration or database change was required.
- Notifications are generated for event approval/rejection, event
  registration/cancellation, evidence acceptance/rejection, complaint status
  changes, and certificate issuance.
- Awareness publication intentionally does not send mass notifications.
- Notification queries and mutations are scoped to the authenticated
  recipient. Read and mark-all-as-read actions use antiforgery protection.
- Duplicate notifications are avoided by matching recipient, action type,
  title, message, and related entity.
- Automated authenticated workflow testing remains manual because the local
  database does not contain fabricated test users or workflow records.

### Phase 13 notes

- Added the official `Azure.Storage.Blobs` package version `12.25.0`.
- Extended the existing `IProtectedFileStorage` abstraction with existence and
  deletion operations and implemented both Local and Azure Blob providers.
- Local storage remains the default and continues storing files outside
  `wwwroot`.
- Azure Blob storage uses unique generated keys and a private container; no
  blob URL, storage key, or credential is exposed to users.
- Azure configuration is supplied through environment variables, User Secrets,
  or deployment configuration. Secrets are not stored in `appsettings.json`.
- No database migration was generated or applied.
- Live Azure upload/download/delete testing remains pending because no Azure
  credentials or storage account are configured in this environment.

### Phase 14 notes

- Added official Azure Key Vault configuration and Application Insights
  packages.
- Key Vault is explicitly opt-in through `KeyVault:Enabled` and uses
  `DefaultAzureCredential`, supporting Managed Identity in Azure-hosted
  environments.
- Application Insights is explicitly opt-in through
  `Monitoring:ApplicationInsights:Enabled`.
- Local startup remains independent of Azure credentials.
- Production Azure SQL uses the existing SQL Server provider and an external
  `ConnectionStrings:DefaultConnection` value. The application does not
  apply migrations automatically.
- No migration was generated, applied, or database reset in Phase 14.
- No paid Azure resources were created.
- Live Key Vault, Application Insights, and Azure SQL testing remains pending
  because no Azure resources or credentials are configured locally.

### Phase 15 notes

- Added `.github/workflows/ci.yml` for pushes to `main`, pull requests
  targeting `main`, and manual execution.
- CI uses the .NET 10 SDK, NuGet caching, solution restore, and Release
  build.
- The workflow discovers test projects and runs them when present. No test
  projects currently exist, so no automated tests are claimed.
- Added a separate Release publish-validation job for `Awaaz.Web`, including
  publish-output checks and an artifact upload.
- Added `Awaaz.Web/packages.lock.json` so the workflow's NuGet cache has a
  stable dependency input.
- Added `.gitignore` rules for build output, user-specific files, local
  secrets, protected uploads, local database files, and local
  database/configuration artifacts.
- No GitHub secrets were added, no Azure deployment was configured, and no
  files were pushed to a remote.

### Local prototype readiness

- Verified .NET SDK `10.0.401` and target framework `net10.0`.
- Verified `DESKTOP-TALHA\SQLEXPRESS` connectivity to the online
  `AwaazAppDb` database.
- Verified two applied EF Core migrations:
  `20261105104214_InitialCreate` and
  `20261105113314_AddAwarenessCampaigns`.
- No database reset, recreation, migration generation, or fabricated test data
  was performed.
- Development uses `Storage:Provider=Local`; Key Vault and Application
  Insights are disabled in local configuration.
- Added the standard `UserSecretsId` registration. No admin credentials were
  stored locally during this verification.
- Development startup and public route smoke tests returned HTTP 200 for:
  `/`, `/Home/Privacy`, `/Account/Login`, `/Awareness`,
  `/PlantationEvents`, and `/Maps/Events`.
- Authenticated workflows, admin provisioning with real credentials, file
  uploads, GPS/browser behavior, notifications, and database-backed workflow
  actions still require manual testing with approved test accounts and data.

### Local UI audit notes

- The homepage now reads live counts from the existing database for users,
  approved events, complaints, and published campaigns.
- Upcoming approved plantation events and published awareness campaigns are
  shown only when real records exist; empty states are displayed otherwise.
- Added responsive hero, feature, event, campaign, SDG, and statistics
  sections without adding external image assets or inventing data.
- Public smoke tests returned HTTP 200 for `/`, `/Awareness`,
  `/PlantationEvents`, `/Maps/Events`, and `/Account/Login`.
- Authenticated workflows and browser visual checks remain manual.

### Exhibition readiness notes

- Shared navigation now prioritizes Home, plantation events, awareness, and
  the public map for visitors; authenticated users retain role dashboards,
  notifications, and secure POST logout.
- Login, volunteer registration, organization registration, and access-denied
  pages now use a consistent responsive presentation with accessible labels
  and existing server-side validation.
- Existing Admin, Organization, and Volunteer dashboards retain their
  database-backed queries and now inherit the common card, table, status, and
  spacing treatment.
- Debug and Release builds both completed with zero warnings and errors.
- Public and authentication route smoke tests returned HTTP 200.
- No synthetic demonstration records were created. Authenticated workflows,
  browser visual checks, maps with real coordinates, uploads, and role
  authorization remain manual verification items.

### API-key-free map integration notes

- Existing MapsController and Admin dashboard data endpoints were preserved;
  no database schema or migration changes were made.
- Leaflet 1.9.4 is loaded from the stable unpkg CDN only on map pages.
- Standard OpenStreetMap tiles are loaded on demand with visible attribution;
  no API key, billing account, bulk download, or tile prefetch is used.
- The current OSM Tile Usage Policy is documented in README.md; the
  community-funded tile service is not represented as unlimited hosting.
- Marker data remains server-filtered: public events are approved/upcoming
  only, and Admin report maps remain Admin-authorized.
- Browser tile loading remains dependent on internet access and provider
  availability; a browser check should be completed when those are available.

### A-to-Z audit notes

- Existing controllers, entities, views, migrations, protected storage,
  notifications, certificates, awareness campaigns, complaints, attendance,
  evidence, and role checks were inspected before changes.
- No schema changes, migrations, database reset, demo records, or credentials
  were created by this audit pass.
- Development demo seeding and automated business-rule tests remain separate
  operational verification because demo seeding requires explicit local
  User Secrets and must not touch the existing database implicitly.

### Phase 2 demo and verification notes

- The Development-only seeder was enabled through local User Secrets, ran
  successfully, and was then disabled after verification.
- Created: 6 fictional demo users (Admin, 2 Organizations, 3 Volunteers), 2
  organization profiles, 3 events (approved/pending/rejected), 2
  registrations, 1 qualifying attendance, accepted and pending evidence,
  1 generated eligible certificate, 1 noise report, 1 plantation issue,
  2 complaints with history/referral, 3 campaigns (English/Urdu/draft), and
  2 notifications.
- Restart verification logged `Awaaz development demo data already exists;
  seeding skipped`, confirming idempotence.
- Automated tests: 6 passed using an isolated EF Core in-memory database for
  persistence checks and pure workflow-rule tests. Full SQL Server
  integration and controller E2E tests remain future work.
- Browser verification covered Volunteer, Organization, and Admin login
  dashboards, seeded counts, certificate listing, Admin combined map markers,
  public routes, and unauthenticated protected-route redirects.

### Phase 3 final QA notes

- All 53 Razor views were individually inspected; the checklist is in
  `docs/RAZOR_VIEW_AUDIT.md`. Four partial-view issues were corrected and the
  affected views now render validation scripts through their parent sections.
- Debug and Release builds completed with zero warnings and zero errors.
- Restore completed successfully and the isolated automated suite passed 6/6.
- Browser checks verified the public homepage at desktop (1440px), tablet
  (768px), and mobile (390px) widths without horizontal overflow.
- The public Leaflet map loaded 18 OpenStreetMap tiles and displayed Leaflet
  and OpenStreetMap attribution, zoom, fullscreen, location, and marker
  controls.
- SQL Server integration tests were not run because Docker/Testcontainers is
  unavailable in this environment. The existing tests do not connect to the
  development database.
- Full authenticated volunteer, organization, and admin journeys require the
  locally configured User Secrets passwords and were not claimed as complete
  from anonymous browser checks. No demo passwords are documented or exposed.

### Phase 4 functional and security verification

- [x] Verified existing SQL Server Express connectivity without resetting or
  modifying `AwaazAppDb`.
- [x] Verified Development User Secrets keys without recording secret values.
- [x] Browser-verified Volunteer, Organization, and Admin login/dashboard
  rendering and captured dashboard screenshots.
- [x] Verified anonymous redirects, role-based Access Denied responses,
  cross-volunteer 404 ownership handling, and cross-organization event 404
  ownership handling.
- [x] Verified public map HTTP 200, OpenStreetMap attribution, tile loading,
  controls, and zero console/request failures during a dedicated map check.
- [x] Added `docs/FUNCTIONAL_TEST_REPORT.md` with actual statuses and commands.
- [ ] Complete mutating authenticated workflows without changing existing
  demonstration records.
- [ ] Run disposable SQL Server integration tests; Docker/Testcontainers is
  unavailable on this workstation.
