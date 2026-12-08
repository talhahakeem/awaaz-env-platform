# Database Design

**Awaaz App — Community-Based Environmental Engagement Platform**

## 1. Database Principles

The application will use SQL Server through Entity Framework Core. Identity
tables and application tables will share the database but remain logically
separated by naming and configuration. Application primary keys use
`uniqueidentifier` values. The Identity key will be explicitly configured as
`Guid`, so `ApplicationUser` will use the equivalent of
`IdentityUser<Guid>` and every user foreign key will also be `Guid`. All
business timestamps are stored in UTC.

Foreign keys use restrictive or explicit delete behavior. Historical records,
complaints, evidence, and certificates must not disappear because a user
account or source record is later deactivated.

## 2. Core Identity and Access Entities

### `ApplicationUser`

- `Id` (PK, `Guid`, Identity user key)
- `FullName`
- `Email`, `NormalizedEmail`
- `PhoneNumber` (optional)
- `IsActive`
- `CreatedAtUtc`, `UpdatedAtUtc`

Identity also supplies password, login, claim, token, and role join tables.
ASP.NET Core Identity must be configured with the `Guid` key type consistently
for the user, role, user-role, user-claim, user-login, user-token, and role
claim records. Roles are `Admin`, `Organization`, and `Volunteer`.

### `OrganizationProfile`

- `Id` (PK)
- `UserId` (FK to `ApplicationUser`, unique)
- `OrganizationName`
- `Description`
- `RegistrationNumber` (optional)
- `ContactEmail`
- `ContactPhone`
- `Address`
- `VerificationStatus` (Pending, Approved, Rejected, Suspended)
- `VerificationRemarks`
- `VerifiedByUserId` (nullable FK to `ApplicationUser`)
- `VerifiedAtUtc` (nullable)
- `CreatedAtUtc`, `UpdatedAtUtc`

Only an approved profile can create plantation events.

## 3. Plantation Management Entities

### `PlantationEvent`

- `Id` (PK)
- `OrganizationProfileId` (FK)
- `Title`, `Description`
- `StartAtUtc`, `EndAtUtc`
- `LocationDescription`
- `Latitude`, `Longitude`
- `Capacity`
- `ApprovalStatus` (Draft, PendingApproval, Approved, Rejected, Cancelled)
- `ApprovalRemarks`
- `ReviewedByUserId` (nullable FK)
- `ReviewedAtUtc` (nullable)
- `CreatedAtUtc`, `UpdatedAtUtc`

### `PlantationRegistration`

- `Id` (PK)
- `PlantationEventId` (FK)
- `VolunteerUserId` (FK)
- `RegistrationStatus` (Registered, Cancelled, Attended, NotVerified)
- `RegisteredAtUtc`, `CancelledAtUtc` (nullable)

Unique constraint: `(PlantationEventId, VolunteerUserId)`.

### `AttendanceCheckIn`

- `Id` (PK)
- `PlantationRegistrationId` (FK, unique if only one check-in is allowed)
- `CheckedInAtUtc`
- `Latitude`, `Longitude`
- `DistanceFromEventMeters` (optional calculated value)
- `GpsResult` (WithinExpectedArea, OutsideExpectedArea, Unavailable)
- `Notes`

This records an assisted check-in only. It does not automatically change the
registration to verified participation.

### `EvidenceSubmission`

- `Id` (PK)
- `PlantationRegistrationId` (FK)
- `SubmittedByUserId` (FK)
- `StorageKey`
- `OriginalFileName` (sanitized display value)
- `ContentType`
- `FileSizeBytes`
- `EvidenceStatus` (Pending, Accepted, Rejected)
- `ReviewRemarks`
- `ReviewedByUserId` (nullable FK)
- `SubmittedAtUtc`, `ReviewedAtUtc` (nullable)

### `Certificate`

- `Id` (PK)
- `PlantationRegistrationId` (FK, unique)
- `CertificateNumber` (unique)
- `StorageKey` (or generated PDF document reference)
- `IssuedAtUtc`
- `IssuedByUserId` (FK)

The certificate service checks registration, attendance, accepted evidence, and
organization verification before issuing a certificate. The unique foreign key
on `PlantationRegistrationId` also makes certificate issuance idempotent.

## 4. Noise and Complaint Entities

### `NoiseCategory`

- `Id` (PK)
- `Name`
- `Description`
- `IsActive`

Seeded categories include Vehicle Honking, Loudspeaker, Construction,
Generator, and Other.

### `NoiseReport`

- `Id` (PK)
- `ReporterUserId` (FK)
- `NoiseCategoryId` (FK)
- `OccurredAtUtc` (nullable)
- `LocationDescription`
- `Latitude`, `Longitude`
- `Description`
- `UserEnteredDecibelReading` (nullable decimal)
- `StorageKey` (nullable protected storage reference)
- `OriginalFileName` (nullable sanitized display value)
- `ContentType` (nullable)
- `FileSizeBytes` (nullable)
- `CreatedAtUtc`

The decibel value is explicitly user-entered and informational; no
professional measurement or AI detection is implied.
The photo attachment is optional. When supplied, the file must pass server-side
size, content-type, extension, and content inspection validation before its
metadata is persisted. It is stored through the protected storage abstraction
using a non-public `StorageKey`; authorized access checks are required for
viewing, downloading, replacing, or deleting the photo.

### `PlantationIssue`

- `Id` (PK)
- `PlantationEventId` (nullable FK to `PlantationEvent`)
- `ReporterUserId` (FK to `ApplicationUser`)
- `Title`
- `Description`
- `Latitude` (nullable)
- `Longitude` (nullable)
- `LocationDescription`
- `EvidenceStorageKey` (nullable protected storage reference)
- `EvidenceOriginalFileName` (nullable sanitized display value)
- `EvidenceContentType` (nullable)
- `EvidenceFileSizeBytes` (nullable)
- `Status` (Reported, In Review, Resolved, Rejected)
- `ReviewRemarks` (nullable)
- `ReviewedByUserId` (nullable FK to `ApplicationUser`)
- `ReviewedAtUtc` (nullable)
- `CreatedAtUtc`
- `UpdatedAtUtc`

`PlantationEventId` is populated when the issue concerns a specific event. It
may be null when the application supports a general location-based plantation
issue. In the null case, valid coordinates or a meaningful
`LocationDescription` are required. If an event is supplied, the issue
location may default from the event but remains separately stored so the
reported location and later event edits do not change historical evidence.

The issue is the source record and `Complaint` is the shared case-management
record. A plantation issue may be linked to zero or one complaint through
`Complaint.PlantationIssueId`; complaint status and history are authoritative
for administrative case handling. `PlantationIssue.Status` describes the
source record's intake/review state and must not be used to bypass complaint
authorization. A filtered unique index on `Complaint.PlantationIssueId`
prevents more than one complaint for the same issue.

### `Complaint`

- `Id` (PK)
- `ComplaintReference` (unique)
- `ReporterUserId` (FK)
- `SourceType` (PlantationIssue or NoiseReport)
- `PlantationIssueId` (nullable FK)
- `NoiseReportId` (nullable FK)
- `Status` (Pending, In Review, Forwarded, Resolved, Rejected)
- `CurrentRemarks`
- `CreatedAtUtc`, `UpdatedAtUtc`
- `ClosedAtUtc` (nullable)

`SourceType` must agree with the populated foreign key. The database must
enforce that exactly one source is present with a SQL Server check constraint:

```sql
CHECK (
    (PlantationIssueId IS NOT NULL AND NoiseReportId IS NULL)
    OR
    (PlantationIssueId IS NULL AND NoiseReportId IS NOT NULL)
)
```

The application service validates the same invariant before persistence and
does not accept a client-supplied `SourceType` or reporter identity as proof.
It loads the referenced source, confirms the source type, and confirms that
the current user's `Guid` is allowed to create or view the complaint. Before
creating the complaint, it must also verify that
`Complaint.ReporterUserId` is exactly the `ReporterUserId` stored on the
linked `PlantationIssue` or `NoiseReport`. The service derives the reporter
from the loaded source and rejects any mismatch; it never trusts a posted
reporter ID. A second application/database check should keep
`SourceType = 'PlantationIssue'` paired with `PlantationIssueId IS NOT NULL`
and `NoiseReportId IS NULL`, and the inverse for `NoiseReport`. Filtered unique
indexes on both nullable source foreign keys enforce at most one complaint per
source while allowing unrelated rows to remain null. Because this
cross-table reporter match cannot be enforced by a normal SQL Server row
check constraint, the server-side service validation is mandatory.

### `ComplaintHistory`

- `Id` (PK)
- `ComplaintId` (FK)
- `FromStatus` (nullable)
- `ToStatus`
- `Remarks`
- `ChangedByUserId` (FK)
- `ChangedAtUtc`

### `ComplaintReferral`

- `Id` (PK)
- `ComplaintId` (FK)
- `ReferralName`
- `ReferralReference` (optional)
- `ReferralNotes`
- `ReferredByUserId` (FK)
- `ReferredAtUtc`

Referral information is recorded manually; there is no automatic government
integration.

## 5. Cross-Cutting Entities

### `InAppNotification`

- `Id` (PK)
- `RecipientUserId` (FK)
- `Type`
- `Title`
- `Message`
- `RelatedEntityType`, `RelatedEntityId` (nullable)
- `IsRead`
- `CreatedAtUtc`, `ReadAtUtc` (nullable)

### `AuditLog`

- `Id` (PK)
- `ActorUserId` (nullable FK)
- `Action`
- `EntityType`, `EntityId`
- `Summary`
- `CreatedAtUtc`
- `CorrelationId` (optional)

Do not store passwords, access tokens, or unnecessary full request payloads.

## 6. Relationship Summary

- One `ApplicationUser` may have one `OrganizationProfile`.
- One organization profile has many plantation events.
- One plantation event has many volunteer registrations.
- One volunteer has many registrations.
- One registration may have one attendance check-in and many evidence
  submissions, with at most one issued certificate.
- One plantation event may have many plantation issues.
- One user may report many plantation issues.
- One plantation issue may be linked to zero or one complaint.
- One noise category has many noise reports.
- One noise report may be linked to zero or one complaint.
- One user can report many noise reports and complaints.
- One complaint has many history records, referrals, and notifications.
- One user can receive many notifications and create many audit records.

## 7. Authorization and Certificate Rules

### Evidence authorization

- A volunteer may submit evidence only when the current user owns the
  `PlantationRegistration`, the registration belongs to the selected event,
  and the registration is still valid for evidence submission. A cancelled,
  nonexistent, or unrelated registration is rejected server-side.
- The service loads the registration and current user from the database; it
  never trusts a posted volunteer ID or registration ownership field.
- An organization coordinator may review evidence only when the event belongs
  to that coordinator's approved `OrganizationProfile`. Organization account
  verification and event ownership are rechecked at review time.
- Admins may review evidence when acting within the administrator policy.
  Volunteers cannot accept or reject their own evidence, and an organization
  cannot review another organization's event.
- Only authorized reviewers may set `EvidenceStatus` to `Accepted` or
  `Rejected`. Every decision records reviewer, UTC time, and remarks.
- Evidence is uploaded through a storage abstraction. The database stores a
  protected storage key and validated metadata, never an executable path or an
  assumption that the file is publicly accessible. Download and deletion
  operations repeat the same authorization checks.

### Certificate eligibility

The certificate service may issue a certificate only when all of the following
conditions are true:

1. The `PlantationRegistration` exists, belongs to the requesting volunteer,
   and is not cancelled or otherwise invalid.
2. The registration has a recorded `AttendanceCheckIn`.
3. At least one evidence submission for the registration has
   `EvidenceStatus = Accepted`.
4. The related event belongs to an organization whose
   `OrganizationProfile.VerificationStatus = Approved`.
5. No certificate already exists for the registration.

The service re-queries these conditions inside a transaction, confirms the
requesting user or authorized administrator, and creates the certificate only
after all checks pass. The unique foreign key on
`Certificate.PlantationRegistrationId` protects against duplicate issuance
under concurrent requests; a uniqueness conflict is handled as an explicit
already-issued result, not as a second certificate.

## 8. Constraints and Indexes

- Unique organization profile per organization user.
- Unique event registration per volunteer/event.
- Unique certificate number and certificate per verified registration.
- Filtered unique indexes on `Complaint.PlantationIssueId` and
  `Complaint.NoiseReportId` where each value is not null.
- A check constraint on `Complaint` requires exactly one non-null source
  foreign key; a second check keeps `SourceType` consistent with that source.
- Check constraints for `PlantationIssue` location completeness:
  coordinates must be present together and within valid ranges, or a
  non-empty location description must be present.
- Index event approval status plus start date for public event listings.
- Index plantation issue status plus creation date for review queues.
- Index complaint status plus updated date for admin queues.
- Index notification recipient plus read state plus creation date.
- Index report category and creation date.
- Check constraints for `Capacity > 0`, valid coordinate ranges, non-negative
  file sizes, and reasonable user-entered decibel input bounds.
- Use a transaction with an atomic capacity check when adding a registration.
  A concurrency token or database locking strategy must prevent two concurrent
  requests from exceeding `PlantationEvent.Capacity`.
- Allowed status values must be represented consistently in application
  enums/value objects and database check constraints or controlled lookup
  values. In particular, complaint statuses are exactly `Pending`, `In
  Review`, `Forwarded`, `Resolved`, and `Rejected`; no arbitrary client string
  may create a new state.
- The database persists enum member names exactly as defined in the C# enums.
  Therefore, `ComplaintStatus.InReview` is stored as `InReview`; the UI may
  display the user-facing label `In Review`.
- SQL Server check constraints restrict every enum-backed column to its
  approved values: `OrganizationVerificationStatus` (`Pending`, `Approved`,
  `Rejected`, `Suspended`), `PlantationEventApprovalStatus` (`Draft`,
  `PendingApproval`, `Approved`, `Rejected`, `Cancelled`),
  `PlantationRegistrationStatus` (`Registered`, `Cancelled`, `Attended`,
  `NotVerified`), `GpsResult` (`WithinExpectedArea`,
  `OutsideExpectedArea`, `Unavailable`), `EvidenceStatus` (`Pending`,
  `Accepted`, `Rejected`), `ComplaintSourceType` (`PlantationIssue`,
  `NoiseReport`), `ComplaintStatus` (`Pending`, `InReview`, `Forwarded`,
  `Resolved`, `Rejected`), and `PlantationIssueStatus` (`Reported`, `InReview`,
  `Resolved`, `Rejected`). `ComplaintHistory.FromStatus` remains nullable and
  accepts either `NULL` or one of the persisted `ComplaintStatus` values;
  `ComplaintHistory.ToStatus` requires one valid value.
- Each uploaded file is limited to 50 MB (`52,428,800` bytes). Server-side
  upload validation must enforce the same limit consistently for
  `EvidenceSubmission`, optional `NoiseReport` photos, and optional
  `PlantationIssue` evidence before metadata is persisted.
- `NoiseReport.UserEnteredDecibelReading`, when supplied, must be between 0
  and 200 inclusive. The value is entered by the user for informational
  purposes only and is not a professionally calibrated measurement.
- `PlantationEvent.EndAtUtc` must be later than `StartAtUtc`.
- Optional noise-report photo metadata and optional plantation-issue evidence
  metadata use an all-or-none rule: either all storage key, file name, content
  type, and file size fields are `NULL`, or all are populated. The existing
  complaint source constraint remains in force and independently requires
  exactly one of `PlantationIssueId` and `NoiseReportId`.

## 9. Keys, Delete Behaviors, and Historical Preservation

- All application primary keys are non-null `uniqueidentifier` values. The
  Identity key is explicitly `Guid` (`IdentityUser<Guid>`), and every
  `ApplicationUser` foreign key, including reporter, reviewer, verifier,
  coordinator, actor, referrer, issuer, recipient, and volunteer keys, uses
  `Guid` with the same SQL Server `uniqueidentifier` representation. The
  corresponding ASP.NET Core Identity configuration must use the Guid-key
  overloads consistently for the Identity context, user manager, sign-in
  manager, role manager, and Identity stores.
- Required parent relationships use restrictive delete behavior
  (`DeleteBehavior.Restrict`/`NoAction`) for events, registrations,
  complaints, evidence, certificates, and audit history. A parent cannot be
  physically deleted while historical records depend on it.
- Optional reviewer, referrer, and actor foreign keys use `SetNull` where
  appropriate so deactivating or anonymizing a user does not erase the
  historical action.
- User and organization records should be deactivated or marked suspended
  rather than cascade-deleted. Source reports, complaint history, evidence
  metadata, and certificates remain available for authorized audit.
- `ComplaintHistory`, `AuditLog`, and certificate issuance records are append
  oriented. Status changes add history rows instead of overwriting the audit
  trail.
- Every business timestamp is stored as a UTC `datetime2` value and is written
  using `DateTime.UtcNow` or an equivalent clock abstraction. Display
  conversion to local time occurs only at the UI boundary.

## 10. Retention and File Storage

Files are stored through a storage abstraction. The database stores metadata
and a protected storage key, not arbitrary executable content. Retention and
deletion policies must be documented before production deployment; records
needed for audit or certificate verification should be retained while
respecting privacy requests and institutional policy.
