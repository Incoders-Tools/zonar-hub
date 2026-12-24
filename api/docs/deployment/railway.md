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
[System administrator](#system-administrator). Then, only when `DemoData__TournamentSlug` is set, it seeds demo data;
see [Demo data](#demo-data).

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
