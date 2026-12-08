# Development Roadmap

**Awaaz App — Community-Based Environmental Engagement Platform**

## Phase 1 — Project Initialization

**Status: Complete**

- Created `AwaazApp.sln` and the `Awaaz.Web` MVC project.
- Configured the installed stable .NET SDK.
- Verified the default MVC folders, startup file, and configuration.
- Confirmed restore and build success.

## Phase 2 — Requirements, Architecture and Database Planning

**Status: Complete**

- Document functional and non-functional requirements.
- Define module boundaries and the modular monolith structure.
- Define roles, permissions, workflows, business rules, security, privacy, and
  file-upload considerations.
- Design the database entities, relationships, constraints, and indexes.
- Confirm alignment with SDGs 3, 11, 13, and 15.

## Phase 3 — Foundation and Persistence

**Status: Pending approval**

- Add only the required EF Core, SQL Server, and Identity packages.
- Add `ApplicationUser`, Identity roles, `ApplicationDbContext`, and initial
  configuration.
- Add database entities and fluent configurations from the approved design.
- Create and review the first migration.
- Configure local development connection settings without committing secrets.

## Phase 4 — Identity, RBAC and Organization Verification

**Status: Pending**

- Add registration/login views for volunteers and organization applicants.
- Seed or provision the Admin role without public admin registration.
- Implement organization verification and account status rules.
- Add authorization policies and ownership checks.
- Add tests for role boundaries and verification states.

## Phase 5 — Plantation Management

**Status: Pending**

- Implement event creation, approval, public listing, capacity, and
  registration.
- Add GPS-assisted check-in with explicit non-proof semantics.
- Add protected evidence uploads and organization verification.
- Generate certificates only after successful verification.
- Add plantation issue submission.

## Phase 6 — Noise Reporting and Awareness

**Status: Pending**

- Implement categorized noise reports with location and optional evidence.
- Validate optional user-entered decibel readings as informational values.
- Add admin-managed awareness campaigns.
- Explicitly exclude AI detection and professional measurement claims.

## Phase 7 — Shared Complaint Management and Notifications

**Status: Pending**

- Implement the five complaint statuses and transition history.
- Add admin remarks and manual referral information.
- Add in-app notifications for workflow changes.
- Add admin queues, reporter views, and audit records.

## Phase 8 — UX, Maps and Quality

**Status: Pending**

- Apply Bootstrap 5 responsive layouts and accessible form patterns.
- Integrate API-key-free Leaflet.js with OpenStreetMap-compatible roadmap tiles,
  attribution, responsive controls, and location display.
- Add unit and integration tests for core workflows.
- Review file security, privacy, authorization, validation, and concurrency.
- Run restore, build, tests, and a manual acceptance checklist.

## Phase 9 — Deployment Preparation

**Status: Pending**

- Configure production-safe settings and secret management.
- Prepare Azure-compatible SQL Server and protected file storage.
- Add logging, monitoring, backups, and deployment documentation.
- Validate that no out-of-scope feature has entered the release.

## Team Delivery Guidance

A four-member team can work by module after the shared foundation is approved:

1. Identity, access, and organization verification.
2. Plantation management.
3. Noise reporting and maps.
4. Complaint management, notifications, testing, and integration.

All members should follow the same service, validation, authorization, naming,
and migration practices. Cross-module changes should be reviewed together
before merging.
