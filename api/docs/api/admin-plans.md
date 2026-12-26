# Plans and the monthly tournament limit

Every organization has a plan, and the plan limits how many tournaments the organization may have in one calendar month (S6 of `zonar-hub/odd/tasks/production-review-round-4.md`). This round has no plan management API: the plans are a seeded catalog, and every organization has the initial plan.
Code: `ZonarHub.Domain/Plans/` (`Plan`, `PlanMonthLimit`), `ZonarHub.Application/Features/AdminTournaments/TournamentPlanGuard.cs`, used by the create and update handlers.
Persistence: table `plans` and column `organizations.plan_id` (migration `AddPlans`, see the [data dictionary](../persistence/data-dictionary.md)).

## Plans

| Key | Name | `max_tournaments_per_month` |
| --- | --- | --- |
| `initial` | Inicial | 1 |

`max_tournaments_per_month` null means unlimited. Migration `AddPlans` created the catalog and assigned `initial` to every existing organization. Every new organization gets `initial`, whatever creates it: the admin create (`POST /api/admin/organizations`), onboarding, or a direct insert (the column default).

## Organizations

The organization admin responses (`GET /api/admin/organizations`, `GET`/`POST`/`PUT /api/admin/organizations[/{id}]`) carry the plan, read-only:

- `planKey`: the plan key, for example `initial`.
- `planName`: the plan name, for example `Inicial`.

The create and update bodies do not accept a plan, and an update keeps it.

## Tournaments

The limit applies to `POST /api/admin/tournaments` and `PUT /api/admin/tournaments/{id}`:

- A tournament occupies every calendar month its dates touch, from `startDate` to `endDate`, both included. A tournament from 28 June to 2 July occupies June and July.
- A tournament with the `cancelled` status occupies nothing: cancelled tournaments never count, and creating a cancelled tournament is never refused.
- A create is refused when, in any of its months, the organization's other non-cancelled tournaments already reach the plan's `max_tournaments_per_month`. With the initial plan, that means another non-cancelled tournament in any of those months.
- An update is checked the same way, without counting the tournament itself, only when it changes `startDate` or `endDate`, or un-cancels the tournament (from `cancelled` to any other status). An update that keeps the dates, and the cancelled state, is never refused, so tournaments that already share a month stay valid and editable. An update that sets `cancelled` is never refused.
- An organization with an unlimited plan is never refused.
- A system administrator caller is never refused. The demo data seeding acts as a system administrator.

The refusal is `409` with `code` `tournaments.plan_month_limit` and `detail` `tournaments.errors.plan_month_limit`, and nothing is written. It is checked after the request validation (`400` errors) and the tenant rule (`403`, `404`). The web shows "Tu plan permite 1 torneo por mes y ese mes ya tiene un torneo.".

The tournament status changes only through `PUT /api/admin/tournaments/{id}` (its `status` field), so un-cancelling is always checked.
