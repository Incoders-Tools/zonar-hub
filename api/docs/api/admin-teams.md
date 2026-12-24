# Admin teams API

Teams of players for team sports (S1 to S4 of `zonar-hub/odd/tasks/teams.md`): a team is made of players of the organization, teams tournaments register teams, and the draw names the team.
Code: `ZonarHub.ApiService/Endpoints/Admin/Circuit/Teams/`, `ZonarHub.Application/Features/Teams/`, `ZonarHub.Domain/Teams/`.
Persistence: tables `teams` and `team_members`, `tournaments.team_min_members` and `team_max_members`, `tournament_registrations.team_id` (migration `AddTeams`).

## Access

Every route requires the `AdminOrAbove` policy and applies the organization tenant rule: system administrators may manage any organization, other callers only an organization of their own tenant. Unknown or foreign organizations return `403 tournaments.forbidden`. Errors are RFC 7807 problems with `code` and `detail` (`teams.errors.*`).

## Routes

| Route | Result |
| --- | --- |
| `GET /api/admin/organizations/{organizationId}/teams?sportId=&status=&search=&page=&pageSize=` | `200` page `{ items, page, pageSize, totalCount, totalPages, hasPreviousPage, hasNextPage }`, `400 teams.invalid_status` |
| `GET …/teams/{teamId}` | `200` team, `404 teams.not_found` |
| `POST …/teams` | `201` team, `400 teams.*`, `409 teams.name_taken` |
| `PUT …/teams/{teamId}` | `200` team, `400`, `404`, `409` as above |
| `DELETE …/teams/{teamId}` | `204`, `404 teams.not_found`, `409 teams.in_use` |
| `POST …/teams/{teamId}/approve` | `204`, `404 teams.not_found` |
| `POST …/teams/{teamId}/reject` | `204`, `404 teams.not_found`, `409 teams.invalid_status_transition` |

## Team

```json
{
  "id": "…", "organizationId": "…", "sportId": "…", "name": "Los Halcones", "categoryId": null,
  "logoUrl": null, "notes": null, "isActive": true, "status": "active", "pendingSince": null,
  "captainPlayerId": "…",
  "members": [ { "playerId": "…", "displayName": "Ana Gil", "isCaptain": true } ],
  "createdAt": "2026-12-24T12:00:00Z", "updatedAt": "2026-12-24T12:00:00Z"
}
```

- `status` is `active` (approved), `pending_approval` (created on the public registration form) or `rejected`; `pendingSince` is set only while `pending_approval`. `members` keep the order they were given in.
- **List.** `search` is a case-insensitive contains match on the name; `sportId` and `status` filter. Without `status` the list shows every status except `rejected`. Ordered by name and id; `page` defaults to 1, `pageSize` to 20 (at most 200).
- **Body** of create and update: `{ name, sportId, categoryId?, logoUrl?, notes?, memberPlayerIds: [], captainPlayerId?, isActive }` (`isActive` is only read on update). Rules, in this order:
  - `name` required (`teams.name_required`), at most 120 characters (`teams.name_too_long`); `logoUrl` at most 500 and `notes` at most 2000 characters (`teams.field_too_long`); at most 50 members (`teams.too_many_members`); a repeated or empty member id is `teams.invalid_member`; the captain must be a member (`teams.invalid_captain`).
  - the sport must be enabled for the organization (`teams.sport_not_enabled`); `categoryId` must exist in the catalog (`teams.unknown_category`); every member must be a player of the organization that is not rejected (`teams.invalid_member`; a player pending approval may be a member).
  - the name is unique per organization and sport ignoring case (`409 teams.name_taken`); the same name may be used for another sport.
- A team created here is `active`; an update keeps the status. A player may belong to several teams (S3).
- **Update** replaces the members and the captain. Registrations already made keep the members they were made with.
- **Delete** removes the team and its member list. While a `pending`, `confirmed` or `waitlisted` registration references it the response is `409 teams.in_use`; its `rejected` and `cancelled` registrations keep their participants and lose the team reference.
- **Approve** makes a pending (or rejected) team `active` and clears `pendingSince`; an active team is left as it is. The members keep their own approval.
- **Reject** makes a pending team `rejected`: its registrations still waiting for the organizer (`pending` or `waitlisted`, in any tournament of the organization) are cancelled first, then the team is marked rejected. A rejected team is left as it is; an active one is `409 teams.invalid_status_transition`. If a registration keeps changing meanwhile the request is `409 registrations.concurrent_modification` and the team stays pending.

## Tournament team size

A tournament of the `teams` modality carries `teamMinMembers` and `teamMaxMembers` (`GET`/`POST`/`PUT /api/admin/tournaments[/{id}]`).

- Each is optional (`null` does not restrict) and an integer from 1 to 50, with the minimum not above the maximum; otherwise `400 tournaments.invalid_team_size` and nothing is written.
- Create and update store them only for a `teams` tournament; for any other modality they are stored as `null`. An update replaces both (`null` clears a bound).
- The public form reads them as `teamMinMembers` and `teamMaxMembers` (see [public-registrations.md](public-registrations.md#form-data)).

## Team registrations

See [admin-registrations.md](admin-registrations.md#team-registrations) for the backoffice and [public-registrations.md](public-registrations.md#teams) for the public form.
