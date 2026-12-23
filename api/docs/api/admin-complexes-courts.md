# Admin complexes, courts and dashboard summary access

Organization access of the backoffice catalog (T9 of `zonar-hub/odd/tasks/production-review-round-2.md`).
Code: `ZonarHub.ApiService/Endpoints/Admin/{Catalog/Complexes,Catalog/Courts,Dashboard}/`,
`ZonarHub.Application/Features/{Complexes,Courts,AdminDashboard}/`, the rule itself in
`ZonarHub.Application/Features/AdminTournaments/TournamentOrganizationAccess.cs`.

## Access

- Every route requires the `AdminOrAbove` policy.
- Each route applies the tournament tenant rule to the organization it touches: system administrators may use any
  existing organization; other callers only an organization of their own tenant. A refusal is the tournaments' `403`
  problem (`code` `tournaments.forbidden`, `detail` `tournaments.errors.forbidden`).
- A court belongs to the organization of its complex, so court routes resolve the complex first.
- Unknown ids answer `404` before the access check, like the tournament routes.

| Route | Organization checked | Unknown |
| --- | --- | --- |
| `GET /api/admin/complexes?organizationId=` | `organizationId` (unknown: `403`) | — |
| `POST /api/admin/complexes` | body `organizationId` (unknown: `403`) | — |
| `PUT`, `DELETE /api/admin/complexes/{id}` | the complex's organization | `404 complex.not_found` |
| `POST /api/admin/complexes/save` | body `organizationId`; also requires an active admin assigned to it (bare `403`) | `400` |
| `GET /api/admin/courts` | none: system administrators only, everyone else `403` | — |
| `GET`, `PUT`, `DELETE /api/admin/courts/{id}` | the court's complex's organization | `404 court.not_found` |
| `GET /api/admin/courts/complex/{complexId}`, `POST /api/admin/courts` | the complex's organization | `404 complex.not_found` |
| `GET /api/admin/dashboard/summary?organizationId=` | `organizationId` | `404 admin_dashboard.organization_not_found` |
