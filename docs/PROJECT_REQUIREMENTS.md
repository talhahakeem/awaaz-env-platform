# Awaaz App — Community-Based Environmental Engagement Platform

**Tagline:** Your Voice for a Greener, Healthier Community.

## 1. Purpose and Scope

Awaaz App is a community-based environmental engagement platform that gives
residents a structured way to participate in plantation activities and report
noise pollution. It provides administrative review, organization verification,
volunteer participation tracking, evidence review, complaint referrals, and
in-app notifications.

The first release is a single ASP.NET Core MVC application using Razor Views.
It is a modular monolith, not a collection of services or a separate API.

### In scope

- Organization registration and administrator verification.
- Plantation event creation, review, approval, capacity management, volunteer
  registration, GPS-assisted check-in, photo evidence, verification, and
  certificate generation.
- Noise pollution reports for honking, loudspeakers, construction, generators,
  and other noise sources.
- Shared complaint review with statuses, remarks, referral information, and
  in-app notifications.
- Role-based access for Admin, Organization, and Volunteer.
- Location display with Leaflet.js and OpenStreetMap-compatible tiles; no
  mandatory map API key or billing account.
- Responsive Razor Views using Bootstrap 5.

### Out of scope

- Angular or another separate frontend.
- A separate Web API project, microservices, or a separate mobile application.
- Tree adoption, payments, automatic government integration, or AI-based noise
  detection.
- Claims of professional noise measurement. User-entered decibel readings are
  optional and informational only.

## 2. Functional Requirements

### FR-01 Identity and access

1. A volunteer can register a public account and sign in.
2. An organization can submit an organization account/application for review.
3. An organization account cannot perform organization actions until approved
   by an admin.
4. Admin accounts are provisioned by a controlled administrative process; there
   is no public admin self-registration.
5. Access to actions and pages is enforced using ASP.NET Core Identity roles and
   server-side authorization, not only hidden UI controls.

### FR-02 Plantation management

1. An approved organization can create a plantation event with title,
   description, date/time, location, capacity, and participation instructions.
2. An event remains private or in draft/review state until an admin approves it.
3. Only approved events are publicly listable and open for volunteer
   registration.
4. Volunteers can register while capacity remains and can cancel according to
   the configured event policy.
5. The system prevents duplicate registration and prevents registration after
   capacity is reached.
6. A registered volunteer can submit a GPS-assisted check-in. The check-in
   records location and time but does not, by itself, prove participation.
7. A volunteer can submit photo evidence after participation.
8. The organization can accept or reject submitted evidence with remarks.
9. A PDF certificate can be generated only after the required evidence is
   verified.
10. Users can report plantation-related issues for administrative review.

### FR-03 Noise pollution reporting

1. An authenticated user can submit a noise report with category, location,
   description, and time information.
2. Optional photo evidence and an optional user-entered decibel reading can be
   attached.
3. The form clearly states that decibel readings are user-provided and are not
   professional measurements.
4. The system supports categories for vehicle honking, loudspeakers,
   construction, generators, and other noise.
5. The system prevents unsupported file types and invalid location or numeric
   input.
6. Authorized users can view and process reports according to complaint
   permissions.
7. Awareness campaign content can be published by authorized admins; campaign
   content is informational and does not perform automatic detection.

### FR-04 Shared complaint management

1. Plantation issues and noise reports use a common complaint-management
   workflow where appropriate.
2. A complaint has the statuses Pending, In Review, Forwarded, Resolved, and
   Rejected.
3. Only authorized admins can change complaint status, add internal remarks,
   or record referral information.
4. Status changes and administrative actions are auditable.
5. The reporter receives in-app notifications for relevant status changes.
6. Resolved and rejected complaints retain their history and are not deleted as
   a substitute for closure.

### FR-05 Notifications and evidence

1. The initial release uses in-app notifications only.
2. Notifications identify the event, complaint, or organization action that
   caused them.
3. Uploaded evidence is associated with its owner and business record.
4. Evidence access is authorized and must not rely on a guessable public URL.
5. Certificate generation records the source participation and verification
   decision.

## 3. Non-Functional Requirements

- **Maintainability:** Keep controllers thin; put business rules in
  module-oriented services.
- **Usability:** Provide clear validation messages, responsive Bootstrap 5
  layouts, accessible labels, and understandable status text.
- **Security:** Use Identity, least-privilege authorization, anti-forgery
  protection, server-side validation, safe file handling, and secure
  configuration.
- **Privacy:** Collect only the location, images, and account details needed
  for the stated workflows. Explain location and photo use to users.
- **Reliability:** Enforce capacity, uniqueness, ownership, and state
  transitions on the server and in the database where practical.
- **Performance:** Paginate public lists and complaint queues; avoid loading
  unbounded evidence or notification collections.
- **Accessibility:** Use semantic HTML, keyboard-accessible controls,
  sufficient contrast, and text alternatives for meaningful images.
- **Testability:** Services should be independently testable, with workflow,
  authorization, validation, and capacity tests.
- **Deployability:** Keep configuration externalized so the application can
  later use Azure-hosted SQL Server-compatible storage and file storage.

## 4. Confirmed Sustainable Development Goals

- **SDG 3 — Good Health and Well-being:** Reduce harmful noise exposure and
  support healthier local environments.
- **SDG 11 — Sustainable Cities and Communities:** Enable organized community
  participation and local environmental issue reporting.
- **SDG 13 — Climate Action:** Support plantation activities and climate-aware
  community engagement.
- **SDG 15 — Life on Land:** Encourage tree planting and responsible local
  stewardship of land and green spaces.

## 5. Acceptance Criteria for the Planning Phase

- Requirements distinguish the three application modules and the three roles.
- Every high-value workflow has an owner, state, validation rule, and
  authorization boundary.
- Database design supports auditability, evidence review, and future reporting.
- The architecture remains one MVC application with Razor Views and no API or
  frontend project.
