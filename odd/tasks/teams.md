# Teams

Real teams for team sports: a team is made of players, tournaments by teams register teams, and draws name the team
instead of listing its players. Match scheduling (`odd/tasks/match-scheduling.md`) follows this feature (owner order).
Branch per slice from `dev` → PR into `dev` → promotion to `main`; Railway deploys `main` after CI.

## Specs

- **S1** Teams: "Equipos esta bien que correspondan varios jugadores a un equipo. Un equipo se conforma de jugadores. Pero equipos deberian poder darse de alta asi cuando se conforman grillas para torneos de futbol se menciona al equipo y no a los jugadores uno por uno."
- **S2** Public team registration: "Un delegado busca o crea el equipo (Recomendado)".
- **S3** Membership: "Sí, pero no en el mismo torneo (Recomendado)" — a player may belong to several teams, never to two teams registered in the same tournament.
- **S4** Team size: "Mínimo y máximo por torneo (Recomendado)".
- **S5** (recorded for a later feature, not in this delivery) Standings statistics: "debemos dejar anotado que debemos poder registrar partidos jugados, partidos perdidos, partidos ganados, sets (acumulado de games) de diferencias es decir totales, a favor y en contra y para el caso de futbol goles".

## Tasks

- [x] T1 (S1–S4) API: Team entity with members and captain, admin CRUD with approve/reject, tournament team size, team registrations (admin and public), public team search, draw participants named by team; migration — worker TEAMS-API — commit: see L3
- [x] T2 (S1, S3, S4) Web admin: real Teams ABM (members, captain, pending review), tournament team size fields, registrations workspace and admin create for team tournaments — worker TEAMS-ADMIN — commit: see L3
- [x] T3 (S2) Web public: wizard team mode (search a team or create one with members), contact options from members, public pages naming teams — worker TEAMS-PUBLIC — commit: see L3
- [x] T4 (S1) Demo data: the demo futbol and rugby tournaments use real teams — worker TEAMS-DEMO (after T1) — commit: see L3
- [ ] T5 (S5) Standings statistics — recorded for a later feature (after match scheduling unless the owner reorders)

## Contracts (decision L2)

### Teams (T1 ↔ T2, T3)
- Team DTO: `{ id, organizationId, sportId, name, categoryId, logoUrl, notes, isActive, status: "active" | "pending_approval" | "rejected", pendingSince, captainPlayerId, members: [ { playerId, displayName, isCaptain } ], createdAt, updatedAt }` (`categoryId`, `logoUrl`, `notes`, `pendingSince`, `captainPlayerId` nullable).
- Admin, under `/api/admin/organizations/{organizationId}/teams` (AdminOrAbove + organization access):
  - `GET ?sportId=&status=&search=&page=&pageSize=` → `{ items, page, pageSize, totalCount }` (default excludes rejected).
  - `GET /{teamId}`; `POST` body `{ name, sportId, categoryId?, logoUrl?, notes?, memberPlayerIds: [], captainPlayerId? }` → 201; `PUT /{teamId}` same body plus `isActive`; `DELETE /{teamId}` → 204, 409 `teams.in_use` while it has pending/confirmed/waitlisted registrations.
  - `POST /{teamId}/approve` and `/reject` → 204 (reject cancels the team's pending and waitlisted registrations).
  - Rules: name required, unique per organization and sport ignoring case (409 `teams.name_taken`); sport enabled for the organization (400 `teams.sport_not_enabled`); members are players of the organization that are not rejected (400 `teams.invalid_member`); captain is a member (400 `teams.invalid_captain`).
- Tournament (teams modality only): `teamMinMembers`, `teamMaxMembers` (nullable integers 1–50, min ≤ max; 400 `tournaments.invalid_team_size`).

### Team registrations (T1 ↔ T2, T3)
- Admin create body gains `teamId` (required for teams-modality tournaments, refused otherwise: 400 `registrations.team_required` / `registrations.team_not_allowed`). Registration DTO gains `team: { id, name, memberCount, status } | null`.
- Rules: team of the tournament's sport and organization; member count within the tournament's min/max (400 `registrations.team_size_out_of_range`); no member already in another pending/confirmed/waitlisted registration of the same tournament (409 `registrations.member_already_registered`); one active registration per team per tournament (409 `registrations.team_already_registered`); a pending team's registration stays pending; confirming the registration approves the pending team and its pending players.
- `draw-participants` names team registrations by the team name (and keeps the seed).
- Public:
  - `GET /api/public/tournaments/{slug}/teams?q=` → `{ items: [ { id, name, memberCount, alreadyRegistered } ] }` — active approved teams of the organization and the tournament's sport; `q` ≥ 3 characters (400 `public_registrations.search_too_short`); at most 8; anonymous rate limit; 404 when not public.
  - Submit for a teams tournament: `team: { teamId }` or `team: { name, members: [ { playerId } | typed participant ] }` (the second creates a `pending_approval` team, typed members become pending players). The contact player (`contactPlayerId`) may be any member with an email.
  - Public registration info for teams tournaments gains `teamMinMembers`, `teamMaxMembers`.

## Log

- **L1** (user, original request) "Iniciemos primero 2 y despues el 1. Equipos esta bien que correspondan varios jugadores a un equipo. Un equipo se conforma de jugadores. Pero equipos deberian poder darse de alta asi cuando se conforman grillas para torneos de futbol se menciona al equipo y no a los jugadores uno por uno. Ademas debemos dejar anotado que debemos poder registrar partidos jugados, partidos perdidos, partidos ganados, sets (acumulado de games) de diferencias es decir totales, a favor y en contra y para el caso de futbol goles" — answers: "Un delegado busca o crea el equipo (Recomendado)", "Sí, pero no en el mismo torneo (Recomendado)", "Mínimo y máximo por torneo (Recomendado)".
- **L2** (evidence and parent decisions) The API has no Teams entity; the web Teams page uses a stub repository returning `[]`; the multisport demo stores each team as one multi-player registration with the team name in the notes. Contracts above fixed by the parent so API and web run in parallel; the demo conversion runs after the API.
- **L3** (evidence) Integrated on `feature/teams`: `feat(api)` T1 (migration `20261224221750_AddTeams`: `teams`, `team_members`, tournament member limits, registration `team_id`; a team registration snapshots the members as participants, teams modality allows 50 slots; extra error codes `teams.name_required`, `teams.too_many_members`, `teams.invalid_status_transition`, `registrations.team_not_found`), `feat(api)` T4 (multisport pack creates real teams with limits; pack `teams` converts the legacy multi-player demo registrations in production; confirmed pairs carry `teamName`), `feat(web)` T2 (real Teams ABM, team size fields, team registrations in the workspace), T3 (wizard team mode with a shared public search combobox), plus `feat(web)` confirmed teams show the team name. Gap kept on purpose: the public team search does not expose members, so a circuit team uses a typed contact email. Checks: API 3533 tests, no pending model changes; web 2288 tests; build OK. Independent API verification PASS WITH NOTES (a demo conversion refused after cancelling stays cancelled; a team's sport can change while it has registrations; confirming approves the team's current pending members).
