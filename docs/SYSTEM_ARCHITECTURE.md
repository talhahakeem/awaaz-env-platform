# System Architecture

**Awaaz App — Community-Based Environmental Engagement Platform**

## 1. Architectural Decision

Awaaz App will use a **modular monolithic architecture** within the single
`Awaaz.Web` ASP.NET Core MVC project. Modules are separated by responsibility
and namespace/folder boundaries, but they are deployed as one application and
share one SQL Server database.

This approach is suitable for a four-member university team because it avoids
distributed-system complexity while preserving clear ownership and future
refactoring options.

## 2. Logical Layers

```text
Razor Views / View Components
        |
MVC Controllers (HTTP orchestration and authorization boundaries)
        |
Application Services (use cases and transactions)
        |
Domain Models and business rules
        |
Infrastructure (EF Core, Identity, file storage, notifications, certificates)
        |
SQL Server and protected file storage
```

### Presentation layer

- Razor Views, layouts, partials, view models, validation summaries, and
  Bootstrap 5 styling.
- Leaflet.js and OpenStreetMap-compatible tiles are used for map display;
  server-side coordinate validation remains authoritative.
- Controllers bind input, invoke an application service, and select a view or
  redirect. Controllers do not contain multi-step business rules.

### Application layer

Organize services by module and use case, for example:

- `PlantationEventService`
- `PlantationParticipationService`
- `EvidenceVerificationService`
- `NoiseReportService`
- `ComplaintWorkflowService`
- `NotificationService`
- `CertificateService`

Services validate use-case input, enforce state transitions, coordinate
repositories/EF Core, and return explicit success or validation results.

### Domain layer

Domain entities and value concepts represent events, participation, evidence,
complaints, reports, organizations, and notifications. State changes should be
expressed through named service operations rather than arbitrary controller
property assignments.

### Infrastructure layer

- EF Core `DbContext`, configurations, migrations, and transaction handling.
- ASP.NET Core Identity user and role persistence.
- Protected evidence storage and certificate file generation.
- In-app notification persistence.
- Future Azure adapters should implement the same application-facing
  abstractions without changing controllers.

## 3. Module Boundaries

### Identity and access

Owns users, roles, organization verification state, authorization policies, and
account lifecycle. It is shared infrastructure but has a clear boundary.

### Plantation Management

Owns organizations' plantation events, volunteer registrations, attendance
check-ins, evidence submissions, verification, certificates, and
plantation-related issues.

### Noise Pollution Reporting

Owns noise categories, noise reports, optional evidence, optional
user-entered decibel values, and awareness campaigns.

### Shared Complaint Management

Owns complaint identity, status history, administrative remarks, referrals,
and notification triggers. It receives references to source records rather
than duplicating source-specific details.

### Cross-cutting concerns

Validation, authorization, audit logging, notifications, file handling,
location normalization, error handling, and certificate generation are shared
services with explicit interfaces.

## 4. Suggested Application Organization

The initial project folders can remain beginner-friendly while growing toward:

```text
Awaaz.Web/
  Controllers/
  Data/
    Configurations/
    Migrations/
  Identity/
  Modules/
    Plantation/
      Controllers/
      Services/
      ViewModels/
      Views/
    Noise/
      Controllers/
      Services/
      ViewModels/
      Views/
    Complaints/
      Controllers/
      Services/
      ViewModels/
      Views/
  Models/
  Services/
  Storage/
  Views/
  wwwroot/
```

The team should not create separate projects merely to imitate a larger
enterprise architecture. A namespace and folder boundary is sufficient for
the initial application.

## 5. Request and Workflow Rules

1. Authentication identifies the current user.
2. Authorization policy checks role and, where required, ownership or
   organization verification state.
3. The controller validates the request model and calls one service method.
4. The service revalidates security-sensitive rules and performs the use case.
5. EF Core persists the change in a transaction when multiple records must
   change together.
6. The service records an audit/history record and creates an in-app
   notification when required.
7. The controller redirects after successful POST requests to avoid duplicate
   submissions.

## 6. Location and Mapping

- Store latitude and longitude as decimal values with documented precision.
- Store a human-readable location description separately from coordinates.
- Validate coordinate ranges on the server.
- Do not expose a user's precise location more broadly than the workflow
  requires.
- Display OpenStreetMap attribution and follow the tile provider's current
  usage, caching, and fair-use policy; never bulk-download tiles.
- GPS-assisted attendance is an input to verification, not the final decision.

## 7. Security and Privacy Architecture

- Identity passwords use the framework's password hashing and lockout
  facilities.
- Use role checks plus resource ownership checks; a role alone is not enough
  for private evidence or organization records.
- Use anti-forgery tokens for state-changing form posts.
- Validate all input on the server, including hidden fields and coordinates.
- Store secrets and connection strings outside source control.
- Generate random stored file names, keep uploads outside the public web root,
  validate size/type/content, and authorize download requests.
- Use a safe HTML policy for any future rich text campaign content.
- Record security-sensitive changes without storing unnecessary personal data.

## 8. Error Handling and Observability

Expected validation and authorization failures should return clear user-facing
messages. Unexpected failures should be logged with a correlation context and
shown through a generic error page; no exception should become a
success-shaped fallback. Later Azure deployment can add centralized logging
and monitoring without changing module contracts.
