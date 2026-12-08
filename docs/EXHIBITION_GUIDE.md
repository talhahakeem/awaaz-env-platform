# Awaaz App — Exhibition Demonstration Guide

## 1. Introduction

Awaaz App is a community-based environmental engagement platform. It connects
volunteers, verified organizations, and administrators around local
plantation activities and environmental complaint reporting.

Phase 4 verification results are documented in
[docs/FUNCTIONAL_TEST_REPORT.md](FUNCTIONAL_TEST_REPORT.md).

## 2. Problem and solution

Communities need a trustworthy way to find local environmental activities,
report noise and plantation issues, and follow the progress of those reports.
Awaaz provides role-based workflows, database-backed status tracking,
location-aware records, protected evidence, and participation certificates in
one ASP.NET Core MVC application.

## 3. Main modules

- Public home page, approved event listing, event details, awareness content,
  certificate verification, and API-key-free public event map.
- Volunteer registration, event registration, GPS attendance, evidence upload,
  complaints, notifications, and certificates.
- Organization verification, event management, registration viewing, and
  evidence review.
- Admin organization/event/complaint review, awareness publishing, dashboard
  statistics, and authorized maps.

## 4. Roles

- **Volunteer:** participates in approved events and tracks personal records.
- **Organization:** manages its own events after administrator verification.
- **Admin:** reviews platform workflows and authorized operational data.

## 5. Technology and data

The application is a single ASP.NET Core MVC modular monolith using Razor
Views, Bootstrap, Entity Framework Core, SQL Server, ASP.NET Core Identity,
Leaflet, and OpenStreetMap-compatible tiles. Private uploads use protected
storage outside `wwwroot`. Existing migrations and database records are
preserved.

## 6. Security and privacy

Role and ownership checks are enforced server-side. Public maps contain only
approved upcoming events. Admin maps require Admin authorization. Attendance
coordinates, reporter identity details, protected file paths, and private
evidence are not exposed through public marker endpoints.

## 7. SDG alignment

Awaaz supports exactly these goals:

- **SDG 3 — Good Health and Well-being**
- **SDG 11 — Sustainable Cities and Communities**
- **SDG 13 — Climate Action**
- **SDG 15 — Life on Land**

The application does not claim independently verified environmental impact.

## 8. Suggested live demonstration

1. Open the public home page and explain the purpose and four SDGs.
2. Browse approved plantation events and open an event detail page.
3. Open the public map and show Leaflet controls, OpenStreetMap attribution,
   and real database-backed marker handling.
4. Sign in as a Volunteer and show registered events, complaints,
   notifications, certificates, and the protected dashboard.
5. Sign in as an Organization and show verification status, event management,
   registrations, and evidence review.
6. Sign in as an Admin and show event approval, complaint review, awareness
   publishing, statistics, and the authorized combined map.
7. Open certificate verification as a public visitor and demonstrate that only
   safe verification information is shown.

## 9. Local setup

Configure the administrator through .NET User Secrets as described in
`README.md`, then run:

```powershell
dotnet restore
dotnet run --project .\Awaaz.Web
```

Use fictional local records only for demonstrations. Do not use production
credentials or claim that a workflow was tested unless it was actually
completed against the local database.

For a complete local demonstration dataset, follow the
`Development demonstration data` instructions in `README.md`. The seeder is
disabled by default, Development-only, idempotent, and uses passwords supplied
through User Secrets.

The current verified local demo accounts are:

- Admin: `admin@awaaz.local`
- Organization: `greenlahore@awaaz.local`
- Pending organization: `karachicoast@awaaz.local`
- Volunteers: `demo@awaaz.local`, `volunteer.two@awaaz.local`,
  `volunteer.three@awaaz.local`

Passwords are intentionally not documented here; configure your own through
User Secrets before seeding.

## 10. Known limitations

- The application uses the community-funded OpenStreetMap standard tile
  service for local/student exhibition use. It is not unlimited hosting.
- Browser map rendering requires access to the Leaflet CDN and tile provider.
- Authenticated workflows require suitable local users and database records.
- The automated suite uses an isolated EF Core in-memory database; SQL Server
  integration testing requires disposable SQL Server infrastructure, which is
  not available on the current workstation.
- The Phase 3 browser smoke checks covered public routes and responsive layout;
  complete authenticated journeys remain a local operator verification step
  using the configured Development User Secrets.
- No automatic government integration, professional decibel measurement, or
  independently verified environmental impact calculation is claimed.
