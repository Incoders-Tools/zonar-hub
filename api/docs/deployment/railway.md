# Deployment on Railway

Zonar Hub runs on Railway in the project `zonar-hub`, with one environment, `production`. Railway deploys it from the
`main` branch, so promoting `dev` to `main` releases the product and applies pending database migrations.

Stable link: **https://incoders-tools.github.io/zonar-hub/**. Share this link instead of the Railway URL; see
[Stable link](#stable-link).

## Services

| Service | Source | What it runs |
| --- | --- | --- |
| `Postgres` | Railway PostgreSQL template | The database. It is reachable only over private networking. |
| `api` | Branch `main`, root directory `api`, config `api/railway.json` | The .NET API image from `api/Dockerfile`. It has no public domain. |
| `web` | Branch `main`, root directory `web`, config `web/railway.json` | nginx with the Angular build from `web/Dockerfile`. It has the public domain https://web-production-52eb867b.up.railway.app. |

Requests flow like this:

```text
browser ──https──▶ Railway edge ──▶ web (nginx :PORT)
                                       ├─ /api/*  ──private network (IPv6)──▶ api (Kestrel :PORT) ──▶ Postgres
                                       └─ any other path ─▶ Angular files, falling back to index.html
```

The browser app calls the API on its own origin (`${location.origin}/api`), because the web image is built with an
empty `ZH_API_BASE_URL`. Requests are same-origin, so the API needs no CORS origins.

In the service settings, set the config-as-code path with a leading slash (`/api/railway.json`,
`/web/railway.json`). Railway resolves that path from the repository root, not from the root directory.

## Configuration as code

- `api/railway.json`: Dockerfile build, and deploys only when `api/**` changes. Before each deploy it runs
  `dotnet ZonarHub.ApiService.dll --migrate`. The healthcheck is `/alive`, and the service restarts on failure.
- `web/railway.json`: Dockerfile build, and deploys only when `web/**` changes. The healthcheck is `/`, and the
  service restarts on failure.

### Pre-deploy migration

Railway runs the `preDeployCommand` in the new API image before it switches traffic. The command applies pending
migrations with the configured provider and connection string, then exits:

- With exit code `0`, the deploy goes ahead.
- With exit code `1`, Railway does not deploy the new image, and the previous one keeps serving.

The command never starts the web host; see `ZonarHub.Infrastructure/Persistence/Relational/DatabaseMigrationCommand.cs`.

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
| `ConnectionStrings__ZonarHub` | `Host=${{Postgres.PGHOST}};Port=${{Postgres.PGPORT}};Database=${{Postgres.PGDATABASE}};Username=${{Postgres.PGUSER}};Password=${{Postgres.PGPASSWORD}}`. Railway reference variables, resolved at deploy time; the password never appears in the repository. |
| `Persistence__Provider` | `PostgreSql` |
| `Authentication__Jwt__Secret` | A long random secret, unique to this environment. |
| `Security__TrustForwardedHeaders` | `true`. Every request reaches the API through the edge and nginx. |
| `ASPNETCORE_ENVIRONMENT` | `Production`. The image also sets it by default. |
| `Email__Provider` | `Smtp` |
| `Email__FromAddress`, `Email__FromName` | The sender of registration and account emails. |
| `Email__Smtp__Host`, `Email__Smtp__Port`, `Email__Smtp__UseSsl` | The SMTP server. |
| `Email__Smtp__Username`, `Email__Smtp__Password` | The SMTP credentials. |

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

Open `http://localhost:8080`. To run migrations the way Railway does, run the API image with the command
`dotnet ZonarHub.ApiService.dll --migrate`.

## Stable link

https://incoders-tools.github.io/zonar-hub/ is a GitHub Pages page served from the `gh-pages` branch. Its
`index.html` redirects visitors to the Railway web URL. When the hosting URL changes, for example with a new Railway
domain or a custom domain, people keep using the same link:

1. Check out the `gh-pages` branch.
2. In `index.html`, replace the old URL in its three places: the meta refresh, the `APP_URL` script value and the fallback link (visitors without JavaScript use the first and the last).
3. Commit and push to `gh-pages`. GitHub Pages publishes the change within a few minutes.

## Known limits

- One environment (`production`) and one API replica.
- ASP.NET Core data-protection keys live inside the container and are lost on every redeploy. JWT access and refresh
  tokens do not depend on them. Persist the keys before adding a feature that does.
