# Phase 4 Functional and Security Test Report

Date: 2026-11-06  
Environment: Development, local SQL Server Express, `http://127.0.0.1:5099`  
Database: Existing `AwaazAppDb`; no reset, deletion, migration, or seeding was
performed during this phase.

## Setup verification

| Test | Result | Evidence |
|---|---|---|
| Demo account emails identified | PASS | Six fictional demo emails are documented without passwords. |
| User Secrets configured | PASS | Required secret keys were present; secret values were not recorded. |
| Demo seeder disabled by default | PASS | `AwaazDemo:Enabled` is false. |
| Existing SQL Server connectivity | PASS | `sqlcmd` connected with certificate trust enabled. |
| Existing dataset present | PASS | 8 users, 3 events, 2 registrations, 2 evidence records, 1 certificate. |
| Database reset or migration | PASS | Neither was performed. |

Verified demo email identities:
`admin@awaaz.local`, `greenlahore@awaaz.local`,
`karachicoast@awaaz.local`, `demo@awaaz.local`,
`volunteer.two@awaaz.local`, and `volunteer.three@awaaz.local`.

## Browser workflow verification

| Workflow | Result | Actual verification |
|---|---|---|
| Volunteer login | PASS | Demo volunteer redirected to `/Dashboard/Volunteer`; HTTP 200. |
| Volunteer dashboard | PASS | Database-backed counts, complaint, participation, evidence, and certificate rendered. |
| Volunteer registered-event view | PASS | `/PlantationEvents/MyRegistrations` rendered the seeded registration and actions. |
| Volunteer certificate listing | PASS | Seeded certificate `AWAAZ-DEMO-0001` rendered with Details and Download PDF links. |
| Volunteer certificate details | PASS | Protected certificate details rendered for its owner. |
| Volunteer certificate download | PARTIAL | Browser initiated the PDF download; browser automation treated the download navigation as aborted, so byte-level download verification was not completed. |
| Public certificate verification | NOT TESTED | No certificate mutation or public verification submission was performed in this phase. |
| Registration of a new event | NOT TESTED | Existing records were not changed solely to manufacture a test pass. |
| GPS check-in | NOT TESTED | Existing check-in records were not changed. |
| New evidence upload/review | NOT TESTED | Existing evidence records were not changed and no upload fixture was added. |
| Organization login | PASS | Approved demo organization redirected to `/Dashboard/Organization`; HTTP 200. |
| Organization dashboard | PASS | Approval status, event counts, registrations, attendance, and pending evidence rendered. |
| Organization evidence queue | PASS | `/Evidence/Pending` rendered the organization-scoped pending evidence. |
| Cross-organization event edit | PASS | Attempting to edit the other organization’s event returned HTTP 404. |
| New organization event creation | NOT TESTED | Would create a persistent record; no controlled record was needed for route verification. |
| Admin login | PASS | Demo administrator redirected to `/Dashboard/Admin`; HTTP 200. |
| Admin dashboard | PASS | Counts, pending organization/event records, complaints, and location map rendered. |
| Admin event/complaint/campaign mutation | NOT TESTED | Existing workflow records were not approved, rejected, or status-changed during verification. |
| Admin-only maps | PASS | Admin dashboard map rendered event, noise, and plantation issue markers. |

## Security verification

| Test | Result | Actual verification |
|---|---|---|
| Anonymous volunteer dashboard | PASS | Redirected to `/Account/Login?ReturnUrl=%2FDashboard%2FVolunteer`. |
| Anonymous certificates | PASS | Redirected to `/Account/Login?ReturnUrl=%2FCertificates`. |
| Anonymous evidence upload | PASS | Redirected to `/Account/Login` with encoded return URL. |
| Anonymous Admin pages | PASS | Redirected to `/Account/Login`. |
| Volunteer access to Admin dashboard | PASS | Final page was `/Account/AccessDenied?ReturnUrl=%2FDashboard%2FAdmin`. |
| Volunteer access to Admin maps | PASS | Final page was Access Denied. |
| Organization access to Admin pages | PASS | Admin dashboard, events, and maps rendered Access Denied. |
| Volunteer cross-user evidence history | PASS | Other volunteer’s registration ID returned HTTP 404. |
| Volunteer cross-user certificate details/download | PASS | Other volunteer’s certificate ID returned HTTP 404. |
| Organization cross-owner event access | PASS | Other organization’s event edit returned HTTP 404. |
| Missing/invalid ownership ID | PASS | Invalid protected record IDs returned HTTP 404 without a server error page. |
| Antiforgery token rendering | PASS | Login form rendered one request-verification token. Controller POST actions use `[ValidateAntiForgeryToken]`. |
| File type and size validation | PASS | Protected storage enforces 1-byte–50 MB limits, extensions/content types, image signatures, and safe storage paths. |
| Sensitive public exposure | PASS | Public event map contained approved event data and OSM attribution only; protected paths and GPS attendance data were not exposed. |

## Browser and map checks

- Screenshots were captured for Volunteer, Organization, and Admin dashboards.
- Public homepage responsive checks passed at desktop, tablet, and mobile
  widths without horizontal overflow.
- Public event map returned HTTP 200, loaded 9 tiles during this run, showed
  Leaflet and OpenStreetMap attribution, and exposed zoom, fullscreen, location,
  and marker controls.
- Map navigation produced no console errors or failed requests during the
  dedicated map check.
- Earlier navigation checks showed tile `ERR_ABORTED` messages when leaving a
  map page while tiles were still loading; these are navigation cancellations,
  not provider errors.

## Automated and SQL Server tests

| Test | Result |
|---|---|
| `dotnet restore .\AwaazApp.sln` | PASS |
| Debug build | PASS, 0 warnings, 0 errors |
| Release build | PASS, 0 warnings, 0 errors |
| Existing automated tests | PASS, 6/6 |
| Disposable SQL Server integration tests | NOT TESTED |

Docker/Testcontainers is unavailable on this workstation. The existing
automated tests use an isolated EF Core in-memory database and never connect to
the existing `AwaazAppDb`. No disposable SQL Server database was available, so
the development database was not substituted.

## Commands

```powershell
dotnet restore .\AwaazApp.sln
dotnet build .\AwaazApp.sln --configuration Debug
dotnet build .\AwaazApp.sln --configuration Release
dotnet test .\Awaaz.Web.Tests\Awaaz.Web.Tests.csproj --configuration Release
dotnet run --project .\Awaaz.Web\Awaaz.Web.csproj
```

Demo passwords remain in Development User Secrets only. Do not copy them into
source, documentation, command history, or exhibition material.

## Final assessment

**PARTIAL — not yet fully verified for university exhibition.** Public routes,
role login, dashboards, authorization boundaries, ownership checks, protected
storage rules, maps, builds, and automated tests were verified. Complete
mutating Volunteer, Organization, and Admin workflows, public certificate
verification, and disposable SQL Server integration tests remain outstanding.
