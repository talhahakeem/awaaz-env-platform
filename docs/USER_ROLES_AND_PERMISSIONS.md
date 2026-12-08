# User Roles and Permissions

**Awaaz App — Community-Based Environmental Engagement Platform**

## 1. Roles

| Role | Purpose | Account origin |
|---|---|---|
| Admin | Platform governance, verification, approvals, complaint processing, and awareness content | Controlled provisioning; no public self-registration |
| Organization | Manage an organization profile and propose/operate plantation events | Public organization application followed by admin verification |
| Volunteer | Participate in approved events and submit environmental reports | Public registration |

Authentication proves identity; authorization policies also check resource
ownership, organization verification, account status, and workflow state.

## 2. Permission Matrix

| Capability | Admin | Organization | Volunteer |
|---|---:|---:|---:|
| Sign in and manage own account | Yes | Yes | Yes |
| Create public admin account | No | No | No |
| Submit organization application | Yes/on behalf | Yes | No |
| Verify or suspend organization | Yes | No | No |
| Create plantation event | Yes | Approved only | No |
| Submit event for approval | Yes | Approved only | No |
| Approve/reject plantation event | Yes | No | No |
| View approved public events | Yes | Yes | Yes |
| Register for approved event | Yes/on behalf | Optional policy-based | Yes |
| Cancel own registration | Yes | Own registrations | Own registration |
| Perform GPS-assisted check-in | Yes/testing | As event operator | Own registration |
| Submit participation evidence | Yes/testing | As verifier | Own registration |
| Verify organization evidence | Yes/oversight | Own event evidence | No |
| Issue/revoke certificate | Authorized admin/service | No | View own |
| Submit noise report | Yes | Yes | Yes |
| Submit plantation issue | Yes | Yes | Yes |
| Change complaint status | Yes | No | No |
| Add complaint remarks/referrals | Yes | No | No |
| Publish awareness campaign | Yes | No | No |
| Read own notifications | Yes | Yes | Yes |
| Access another user's private files | Authorized need only | Own event scope | No |

“Yes” means the role may be granted the capability; every operation still
requires ownership, state, and validation checks.

## 3. Organization Verification Workflow

1. A user submits organization details.
2. The profile is `Pending`.
3. An admin reviews details and supporting information.
4. The admin marks it `Approved`, `Rejected`, or `Suspended` with remarks.
5. The applicant receives an in-app notification.
6. Only `Approved` profiles can create or submit plantation events.

Suspension blocks new organization actions while preserving historical events
and audit records.

## 4. Plantation Authorization Workflow

1. An approved organization creates a draft event.
2. The organization submits it for admin approval.
3. An admin approves or rejects it with remarks.
4. Only approved events appear in public listings.
5. The service checks capacity and duplicate registration atomically.
6. Attendance, evidence, and verification remain separate decisions.

## 5. Complaint Authorization Workflow

- Any authenticated role may submit a permitted report.
- Reporters may view their own complaint and its user-facing status history.
- Admins may review, assign/referral-record, remark, and transition complaints.
- Organizations may see only complaints explicitly authorized for their event or
  organization scope, and cannot change the official status.
- Every status transition records the actor, timestamp, old status, new status,
  and remarks.

## 6. Permission Enforcement Rules

- Use `[Authorize]` and named policies on controllers/actions.
- Add resource-level checks in services for ownership and organization scope.
- Never trust a posted user ID, role, organization ID, status, or file path.
- Use anti-forgery protection on all state-changing MVC forms.
- Recheck account active state and organization verification at command time.
- Return an explicit forbidden/not-found result according to the application's
  information-disclosure policy; do not reveal private record existence.
