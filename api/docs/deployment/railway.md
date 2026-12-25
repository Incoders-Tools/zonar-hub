# Deployment on Railway

Zonar Hub runs on Railway in the project `zonar-hub`, with one environment, `production`. Railway deploys it from the
`main` branch, so promoting `dev` to `main` releases the product; the new API container applies pending database
migrations when it starts.

Stable link: **https://incoders-tools.github.io/zonar-hub/**. Share this link instead of the Railway URL; see
[Stable link](#stable-link).

## Services

| Service | Source | What it runs |
| --- | --- | --- |
| `Postgres` | Railway PostgreSQL template | The database. It is reachable only over private networking. |
| `api` | Repository `Incoders-Tools/zonar-hub`, branch `main`, root directory `/api` | The .NET API image from `api/Dockerfile`. It has no public domain. |
| `web` | Repository `Incoders-Tools/zonar-hub`, branch `main`, root directory `/web` | nginx with the Angular build from `web/Dockerfile`. It has the public domain https://web-production-52eb867b.up.railway.app. |

Requests flow like this:

```text
browser ──https──▶ Railway edge ──▶ web (nginx :PORT)
                                       ├─ /api/*  ──private network (IPv6)──▶ api (Kestrel :PORT) ──▶ Postgres
                                       └─ any other path ─▶ Angular files, falling back to index.html
```

The browser app calls the API on its own origin (`${location.origin}/api`), because the web image is built with an
empty `ZH_API_BASE_URL`. Requests are same-origin, so the API needs no CORS origins.

## Service settings

The only settings in Railway are the source, the root directory of each service and the API healthcheck. The
repository holds no Railway configuration file (Railway deprecated `railway.json`), so the rest comes from the
Dockerfiles:

| Service | Source repository and branch | Root directory | Healthcheck path |
| --- | --- | --- | --- |
| `api` | `Incoders-Tools/zonar-hub`, `main` | `/api` | `/alive` |
| `web` | `Incoders-Tools/zonar-hub`, `main` | `/web` | none |

Railway finds the `Dockerfile` in the root directory and builds it. Leave the start command and the pre-deploy command
empty: a custom start command replaces the image's `CMD` and would skip the migration. Without watch paths, every
push to `main` redeploys both services.

### Migration at container start

The API container starts with `deploy/start.sh`, which runs in this order:

1. `dotnet ZonarHub.ApiService.dll --migrate` applies pending migrations with the configured provider and connection
   string, then exits. It never starts the web host; see
   `ZonarHub.Infrastructure/Persistence/Relational/DatabaseMigrationCommand.cs`.
2. Only when the migration exits with `0`, `exec dotnet ZonarHub.ApiService.dll` starts the API on `PORT`.

When the migration fails, it exits with `1` and the container stops with that code before the API starts. Every
container start runs the migration, including restarts; with nothing pending it applies 0 migrations and goes on.
After the migrations succeed, the same command creates the first system administrator; see
[System administrator](#system-administrator). Then, only when `DemoData__TournamentSlug` is set, it seeds demo data
and the demo data packs listed in `DemoData__Packs`; see [Demo data](#demo-data).

The `api` service has the healthcheck path `/alive`. Railway sends traffic to a new deployment only after `/alive`
answers `200`, so a failed migration fails that deployment and the previous one keeps serving.

### Healthcheck

`GET /alive` is mapped in every environment and needs no token. It answers only the aggregate status of the checks
tagged `live`, as plain text: `200 Healthy` or `503 Unhealthy`. It never returns check names, descriptions or
exception text. `GET /health`, which runs every check, is mapped only in Development.

### Ports and networking

- Both images listen on `PORT`, the port Railway assigns, or on `8080` when `PORT` is unset.
- The API binds every IPv4 and IPv6 interface (`ASPNETCORE_HTTP_PORTS`), because Railway private networking is IPv6.
- nginx resolves the API hostname on each request through Railway's internal DNS (`resolver [fd12::10] valid=10s`).
  A redeploy that changes the API's address therefore never leaves nginx with a stale one.

### Forwarded headers

Railway's edge appends the real client address to `X-Forwarded-For`. nginx passes that header to the API unchanged,
together with `X-Forwarded-Proto` and `X-Forwarded-Host`. With `Security__TrustForwardedHeaders=true`, the API reads
only the last `X-Forwarded-For` hop, the one the edge added. Rate limits and the IP block list therefore apply to the
real client, and a client cannot spoof an earlier hop.

Do not make nginx append `$remote_addr`. If it does, the last hop becomes the edge's address, and every visitor shares
one rate-limit bucket.

## Variables

Values live only in Railway. This page lists names, never values.

### `api`

| Name | Value |
| --- | --- |
| `ConnectionStrings__ZonarHub` | `Host=${{Postgres.PGHOST}};Port=${{Postgres.PGPORT}};Database=${{Postgres.PGDATABASE}};Username=${{Postgres.PGUSER}};Password=${{Postgres.PGPASSWORD}}`. Railway reference variables, resolved at deploy time; the password never appears in the repository. The API adds `GSS Encryption Mode=Disable` unless the string sets that key, because the image has no Kerberos library (`libgssapi_krb5`). |
| `Persistence__Provider` | `PostgreSql` |
| `Authentication__Jwt__Secret` | A long random secret, unique to this environment. |
| `Security__TrustForwardedHeaders` | `true`. Every request reaches the API through the edge and nginx. |
| `ASPNETCORE_ENVIRONMENT` | `Production`. The image also sets it by default. |
| `Email__Provider` | `Resend`. Railway Hobby blocks outbound SMTP, so the `Smtp` provider cannot deliver from Railway. |
| `Email__FromAddress`, `Email__FromName` | The sender of registration and account emails. The address must belong to a domain verified in Resend. Until zonar-hub has its own domain, the sender is `onboarding@resend.dev` with the name `Zonar Hub`; see [Known limits](#known-limits). |
| `Email__Resend__ApiKey` | A Resend API key with sending access only, dedicated to zonar-hub. The owner sets it directly in Railway; it never goes in chat or Git. |
| `Bootstrap__SystemAdmin__Email` | The email of the first system administrator; see [System administrator](#system-administrator). |
| `Bootstrap__SystemAdmin__Password` | That administrator's initial password, at least 8 characters. Generated straight into Railway; it never goes in chat or Git. |
| `DemoData__TournamentSlug` | Optional, development only. The public slug of the tournament that receives demo players and registrations; see [Demo data](#demo-data). |
| `DemoData__Packs` | Optional, development only. A comma list of extra demo data packs for the organization of `DemoData__TournamentSlug` (today: `multisport` and `teams`); see [Demo data packs](#demo-data-packs). |

The API refuses to start when `Email__Provider=Resend` and `Email__Resend__ApiKey` or `Email__FromAddress` is empty;
the error names the setting, never its value.

The Resend sending quota belongs to the owner's Resend account and is shared with the other products that use it. A
dedicated key per product makes its usage visible in Resend and lets the owner revoke it without touching the
others. Each request carries an `Idempotency-Key`, so an HTTP retry never sends the same email twice.

### System administrator

The `--migrate` step creates the first system administrator from `Bootstrap__SystemAdmin__Email` and
`Bootstrap__SystemAdmin__Password` (`ZonarHub.Infrastructure/Bootstrap/SystemAdminBootstrap.cs`):

- Without an email it does nothing.
- When a user with that email exists, it changes nothing: never the password, the role or the verification. Changing
  the variables later does not change the account.
- Otherwise it creates an active user named `System Administrator`, with the role `system_admin`, no tenant or
  organization, the email already verified and the password hashed with BCrypt.
- A missing or shorter than 8 characters password, or an invalid email, is reported in the deploy log by setting name,
  and the account is skipped; a database error while saving it is reported the same way. Either way the deploy
  still succeeds. The log never contains the password.

To read the password, the owner opens the `api` service in the Railway dashboard, goes to **Variables** and reveals
`Bootstrap__SystemAdmin__Password`, then signs in with the email and that password.

### Demo data

> **Warning:** never set `DemoData__TournamentSlug` on an environment with real users or real tournaments. The demo
> players and registrations are ordinary rows: the public page, the draw and the counters show them like real ones.

When `DemoData__TournamentSlug` holds a tournament's public slug, the `--migrate` step seeds that tournament after the
system administrator bootstrap (`ZonarHub.Infrastructure/DemoData/DemoDataSeeder.cs`). It creates, in the tournament's
organization:

- 28 active players with Argentine names whose last name ends with `(Demo)`, emails `demo+1@zonarhub.test` to
  `demo+28@zonarhub.test`, fake documents (`90000001`, ...) and phones (`+54 9 11 5555-0001`, ...), adult birth dates
  and clubs from a short list. Registered players take the tournament's gender and category (a mixed tournament gets a
  man and a woman per pair, one without a category gets categories in rotation); one has the gender `Sin definir`; two
  are spares with a neighbouring category and no registration. Each registration needs its own players, because a
  player holds one active registration per tournament.
- 13 registrations with the note `Demo: inscripción de ejemplo`: 6 confirmed (seed ranks 1 to 4 on the first four), 3
  pending, 2 waitlisted, 1 cancelled, and 1 pending pair with the `Sin definir` player, flagged for gender review when
  the tournament has a gender.

The registrations go through the same use cases as the backoffice, acting as an existing active system administrator
(the one from `Bootstrap__SystemAdmin__Email`, else the oldest), so capacity, eligibility, payment status and revisions
follow the normal rules. When the places run out, a confirmation is requested as pending instead, and the store may
waitlist it. A registration the rules refuse is reported in the deploy log by its error code, and the rest go on. The
log ends with one line that counts the players and the registrations by status.

- Without the variable, nothing happens.
- Idempotency: when the organization already has a player with a `demo+N@zonarhub.test` email, nothing changes, so
  every later container start is a no-op. A run that stopped halfway is not repeated either.
- An unknown slug, a missing system administrator or a database error is reported in the deploy log by setting name,
  and the deploy still succeeds.
- To stop seeding, remove the variable. The demo data stays; delete it from the backoffice if needed.

#### Demo data packs

> **Warning:** a pack adds public tournaments that anyone with the link can register in, enables sports for the
> organization and adds a complex. Set `DemoData__Packs` only on a development environment, together with
> `DemoData__TournamentSlug`.

`DemoData__Packs` holds a comma list of packs (case and spaces do not matter; a repeated name runs once). After the
tournament seeding above, the `--migrate` step runs each pack for the organization of the `DemoData__TournamentSlug`
tournament (`ZonarHub.Infrastructure/DemoData/DemoDataPacks.cs`), acting as the same system administrator and through
the same backoffice use cases. To enable the pack, set `DemoData__Packs=multisport` on the `api` service and redeploy.
Packs run in the listed order.

The `multisport` pack (`DemoMultisportPack.cs`) creates:

- The sports Tenis, Pickleball, Futbol and Rugby enabled for the organization; the sports it had (padel included) stay.
- The complex `Complejo Demo Multideporte` (key `demo-multisport`) with 6 courts: 2 for tenis, 2 for pickleball, 1 for
  futbol and 1 for rugby. A complex with that key is reused.
- 4 public tournaments with the complex and the courts of their sport, registrations open from the deploy day (UTC) for
  20 days and played 27 and 28 days after it:

  | Tournament | Sport, modality | Gender, category | Places | Registrations |
  | --- | --- | --- | --- | --- |
  | Demo Tenis Singles | tenis, single | Caballeros, 5ª, tolerance 1 | 8 | 4 confirmed, 2 pending, 1 waitlisted |
  | Demo Pickleball Dobles Mixto | pickleball, doubles | Mixto, 6ª, tolerance 1 | 8 | 3 confirmed, 2 pending, 1 waitlisted |
  | Demo Fútbol 5 Libre | futbol, teams (5 to 10 members) | none, none | 8 | 6 teams of 6: 3 confirmed, 2 pending, 1 waitlisted |
  | Demo Rugby Seven | rugby, teams (7 to 12 members) | Caballeros, none | 6 | 4 teams of 7: 2 confirmed, 1 pending, 1 waitlisted |

- 93 demo players, numbered after the highest `demo+N@zonarhub.test` email or `9000NNNN` document of the organization:
  9 for tenis (one of 4ª, inside the tolerance, is confirmed; one spare of 3ª is outside it), 14 for pickleball (one
  woman of 7ª), 36 for futbol, 28 for rugby, and 6 spares of the `DemoData__TournamentSlug` tournament with its gender
  and category, with emails and no registration (to try the player search and the contact email options). 23 players
  have no email. The contact of each registration is its first player with an email.
- 10 active teams (6 for futbol, 4 for rugby) with the notes `Demo: equipo de ejemplo`, each made of its own demo
  players, the first one captain. Each team is registered by its id; its name is also in the registration's notes
  (`Demo: equipo Los Halcones`) and in the players' club.

The `teams` pack (`DemoTeamsPack.cs`) is for an organization where `multisport` ran before the API had teams (production):
there each futbol and rugby team is one registration of players, with the team name only in its notes. In the
tournaments with the keys `demo-multisport-futbol` and `demo-multisport-rugby` it:

- Sets the member limits (futbol 5 to 10, rugby 7 to 12) when the tournament has none; limits already set stay.
- Turns each `pending`, `confirmed` or `waitlisted` registration without a team, in registration order, into a team: the
  name comes after `Demo: equipo ` in the notes, the members are its players in slot order, the first one captain, and
  the team gets the notes `Demo: equipo de ejemplo`. The old registration is cancelled through the backoffice
  transition, then the team is registered with the same status, contact, notes and name consent. At the end the
  converted confirmed registrations get their old seed ranks back.
- Reports in the deploy log, and leaves as it is, a registration whose notes name no team, whose player count is outside
  the limits, whose team is refused (for example a team that is not a demo one already has the name) or whose
  cancellation is refused. If the team is refused after the old registration was cancelled, the log says so and that
  registration stays cancelled.

To convert production, set `DemoData__Packs=teams` (or `multisport,teams`) and redeploy.

Both packs end with the futbol draw step (`DemoFutbolDraw.cs`), which gives `Demo Fútbol 5 Libre` (key
`demo-multisport-futbol`) data for the goals standings and the tournament statistics:

- It runs after the pack's seeding, also when the `multisport` pack finds its tournaments and seeds nothing.
- It does nothing when the organization has no such tournament or the tournament already has a draw (draft or
  published, the demo's or an organizer's).
- It waits, with a log line and no write, while the tournament has fewer than 3 confirmed registrations or a confirmed
  one without a team. So with `multisport,teams` on an organization whose futbol registrations are still of players
  (production before the conversion), `multisport` waits and `teams` draws right after converting them; on a fresh
  organization `multisport` draws.
- Otherwise, through the backoffice use cases, it imports the confirmed registrations as draw participants (their
  registration ids kept), saves a round-robin draw of teams with `goals` scoring (seeded, seed `2026`) and publishes it,
  then records two results from the admin: the first match in round order 3-1 (home wins), the second 1-1 (a draw). The
  other matches stay scheduled.
- A refused step is reported as the pack's failure, with the refused use case's error code and message key. A draw
  saved before the failure stays as it is and later runs skip it; delete the draw from the backoffice to let the step
  run again.

A failing pack logs `Demo data pack '<pack>' from DemoData:Packs failed: <reason>` and the deploy goes on. The reason
is the exception's message followed by those of its inner exceptions, joined by ` ---> `, so a database refusal or a
connection failure keeps its cause, for example `An error occurred while saving the entity changes. See the inner
exception for details. ---> P0001: ...`.

The log has one line per pack that counts what it created, by tournament and registration status, and one line from
the futbol draw step when it draws or waits.

- Idempotency, per pack and organization: every tournament of a pack has the key `demo-<pack>-<sport>`, for example
  `demo-multisport-tenis`. When the organization already has a tournament whose key starts with `demo-<pack>-`, the pack
  writes nothing. The tournaments are created before any player, so a run that stopped halfway is not repeated.
  To run a pack again, delete its tournaments from the backoffice (or change their keys).
- The `teams` pack creates no tournament and keeps its own idempotency: a converted registration is cancelled and its
  replacement has a team, so a later run finds nothing to convert and writes nothing (`nothing changed in the demo team
  tournaments`). A demo team of the sport with the same name, left by a run that stopped halfway, is reused. On a fresh
  organization `multisport,teams` leaves `teams` nothing to do.
- An unknown pack name is reported in the deploy log and ignored; the other packs still run.
- `DemoData__Packs` without `DemoData__TournamentSlug`, an unknown slug, a missing system administrator, a missing
  catalog sport or a refused write is reported in the deploy log, and the deploy still succeeds.
- To stop, remove the variable. The demo data stays; delete it from the backoffice if needed.

### `web`

| Name | Value |
| --- | --- |
| `API_INTERNAL_URL` | `http://api.railway.internal:8080`: the API's private address, as scheme, host and port. Do not add a path or a trailing slash: with one, nginx would replace the request path. |

`PORT` is set by Railway. `DNS_RESOLVER` defaults to `[fd12::10]` and only needs a value outside Railway. For example,
a local Docker network uses `127.0.0.11`.

## Build and run locally

From the repository root:

```bash
docker build -t zonar-hub-api api
docker build -t zonar-hub-web web

docker network create zonar-hub
docker run -d --name api --network zonar-hub -e PORT=8080 \
  -e ConnectionStrings__ZonarHub=... -e Authentication__Jwt__Secret=... zonar-hub-api
docker run -d --name web --network zonar-hub -p 8080:8080 \
  -e API_INTERNAL_URL=http://api:8080 -e DNS_RESOLVER=127.0.0.11 zonar-hub-web
```

Open `http://localhost:8080`. The API container applies pending migrations before it starts listening, the same way
it does on Railway. To only migrate, run the API image with the command `dotnet ZonarHub.ApiService.dll --migrate`.

## Stable link

https://incoders-tools.github.io/zonar-hub/ is a GitHub Pages page served from the `gh-pages` branch. Its
`index.html` redirects visitors to the Railway web URL. When the hosting URL changes, for example with a new Railway
domain or a custom domain, people keep using the same link:

1. Check out the `gh-pages` branch.
2. In `index.html`, replace the old URL in its three places: the meta refresh, the `APP_URL` script value and the fallback link (visitors without JavaScript use the first and the last).
3. Commit and push to `gh-pages`. GitHub Pages publishes the change within a few minutes.

## Known limits

- One environment (`production`) and one API replica.
- The sender is Resend's shared test address `onboarding@resend.dev`. Resend delivers from it only to the address that
  owns the Resend account, so only that inbox receives verification and password-reset codes. When zonar-hub has a
  domain verified in Resend, change `Email__FromAddress` to an address on it; no code changes.
- ASP.NET Core data-protection keys live inside the container and are lost on every redeploy. JWT access and refresh
  tokens do not depend on them. Persist the keys before adding a feature that does.
