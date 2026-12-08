# Razor View Audit

Phase 3 audit of all 53 `.cshtml` views. `PASS` means no concrete defect was
found in the inspected view; `PARTIAL` records a limited issue that was fixed
in this phase.

| Area | View | Status |
|---|---|---|
| Account | `Account/AccessDenied.cshtml` | PASS |
| Account | `Account/Login.cshtml` | PASS |
| Account | `Account/RegisterOrganization.cshtml` | PASS |
| Account | `Account/RegisterVolunteer.cshtml` | PASS |
| Admin awareness | `AdminAwareness/Create.cshtml` | PASS |
| Admin awareness | `AdminAwareness/Details.cshtml` | PASS |
| Admin awareness | `AdminAwareness/Edit.cshtml` | PASS |
| Admin awareness | `AdminAwareness/Index.cshtml` | PASS |
| Admin awareness | `AdminAwareness/_Form.cshtml` | PASS |
| Admin complaints | `AdminComplaints/Details.cshtml` | PASS |
| Admin complaints | `AdminComplaints/Index.cshtml` | PASS |
| Admin events | `AdminEvents/Details.cshtml` | PASS |
| Admin events | `AdminEvents/Index.cshtml` | PASS |
| Attendance | `Attendance/CheckIn.cshtml` | PASS |
| Awareness | `Awareness/Details.cshtml` | PASS |
| Awareness | `Awareness/Index.cshtml` | PASS |
| Certificates | `Certificates/Details.cshtml` | PASS |
| Certificates | `Certificates/Index.cshtml` | PASS |
| Certificates | `Certificates/Verify.cshtml` | PASS |
| Dashboards | `Dashboard/Admin.cshtml` | PASS |
| Dashboards | `Dashboard/Organization.cshtml` | PASS |
| Dashboards | `Dashboard/Volunteer.cshtml` | PASS |
| Dashboards | `Dashboard/_EmptyOrTable.cshtml` | PASS |
| Evidence | `Evidence/History.cshtml` | PASS |
| Evidence | `Evidence/Pending.cshtml` | PASS |
| Evidence | `Evidence/Review.cshtml` | PASS |
| Evidence | `Evidence/Upload.cshtml` | PASS |
| Home | `Home/Index.cshtml` | PASS |
| Home | `Home/Privacy.cshtml` | PASS |
| Maps | `Maps/Events.cshtml` | PASS |
| Maps | `Maps/Noise.cshtml` | PASS |
| Maps | `Maps/PlantationIssues.cshtml` | PASS |
| Noise reports | `NoiseReports/Create.cshtml` | PASS |
| Noise reports | `NoiseReports/Details.cshtml` | PASS |
| Noise reports | `NoiseReports/Index.cshtml` | PASS |
| Notifications | `Notifications/Index.cshtml` | PASS |
| Organization events | `OrganizationEvents/Create.cshtml` | PASS |
| Organization events | `OrganizationEvents/Edit.cshtml` | PASS |
| Organization events | `OrganizationEvents/Index.cshtml` | PASS |
| Organization events | `OrganizationEvents/Registrations.cshtml` | PASS |
| Organization events | `OrganizationEvents/_EventForm.cshtml` | PASS |
| Plantation events | `PlantationEvents/Details.cshtml` | PASS |
| Plantation events | `PlantationEvents/Index.cshtml` | PASS |
| Plantation events | `PlantationEvents/MyRegistrations.cshtml` | PASS |
| Plantation issues | `PlantationIssues/Create.cshtml` | PASS |
| Plantation issues | `PlantationIssues/Details.cshtml` | PASS |
| Plantation issues | `PlantationIssues/Index.cshtml` | PASS |
| Shared | `Shared/_Layout.cshtml` | PASS |
| Shared | `Shared/_ValidationScriptsPartial.cshtml` | PASS |
| Shared | `Shared/Components/NotificationBell/Default.cshtml` | PASS |
| Shared | `Shared/Error.cshtml` | PASS |
| Root | `Views/_ViewImports.cshtml` | PASS |
| Root | `Views/_ViewStart.cshtml` | PASS |

## Fixes made

- Moved validation script sections from the awareness and organization-event
  partials into their parent views so scripts load after the shared jQuery
  dependency.
- Repaired the event details view control-flow boundary so unauthenticated
  visitors receive the sign-in action and the map script section renders
  independently.
