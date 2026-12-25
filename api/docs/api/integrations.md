# Integration API v1

API for systems that report results on behalf of an organization: a WhatsApp bot, an audio transcription service or any other integration (S2 and T2 of `zonar-hub/odd/tasks/results-and-registration-polish.md`).
A recorded result goes through the same rules as the admin draw, so the bracket, the admin screens and the public tournament page show it at once.
Code: `ZonarHub.ApiService/Endpoints/Integrations/`, `ZonarHub.ApiService/Security/ApiKeys/`, `ZonarHub.Application/Features/Integrations/`, `ZonarHub.Application/Features/ApiKeys/`.

## Endpoints

| Route | Scope | Result |
| --- | --- | --- |
| `GET /api/integrations/v1/tournaments?status=active\|all` | `tournaments:read` | `200` `{ items }` |
| `GET /api/integrations/v1/tournaments/{tournamentId}/matches?status=pending\|played\|all&participant=<text>` | `tournaments:read` | `200` `{ items }` |
| `PUT /api/integrations/v1/tournaments/{tournamentId}/matches/{matchId}/result` | `results:write` | `200` `{ match, nextMatch }` |

- Errors are RFC 7807 problems: `code` is the stable error code and `detail` its message key (`integrations.errors.*`, `draws.errors.*`).
- Every call is limited to the key's organization. A tournament of another organization answers exactly like one that does not exist: `404 integrations.tournament_not_found`.
- Times are UTC. Times you send are ISO-8601 with an offset and are stored in UTC.

## Authentication

Send the key in the `X-Api-Key` header. Nothing else authenticates these endpoints: a bearer token is ignored, so a request with only `Authorization: Bearer …` gets `401`. In the other direction, the admin and user endpoints accept only the bearer token and never an API key.

```bash
curl -H "X-Api-Key: zhk_Ab12Cd34Ef56_<secret>" https://api.example.com/api/integrations/v1/tournaments
```

- **Format.** `zhk_<prefix>_<secret>`: a 12-character prefix and a 43-character secret, both base62, generated with a cryptographic random generator (about 256 bits in the secret).
- **Storage.** The API stores only the SHA-256 hash of the key and compares hashes in constant time. The full key is shown once, when it is created. If it is lost, revoke it and create another.
- **Refusal.** A missing, repeated, malformed, unknown, wrong or revoked key gets the same answer: `401` with `WWW-Authenticate: ApiKey` and code `integrations.unauthorized`. The response never says which case it was.
- **Scopes.** A key without the endpoint's scope gets `403 integrations.insufficient_scope`.
- **Last use.** Each authenticated call records the key's `lastUsedAtUtc`, written at most once per minute.

### Scopes

| Scope | Allows |
| --- | --- |
| `tournaments:read` | List the organization's tournaments and their matches. |
| `results:write` | Record match results. |

A bot that looks up a match before recording its result needs both.

## Managing keys

Organization administrators manage keys in the back office. These endpoints take the bearer token with policy `AdminOrAbove` and access to the organization. System administrators may manage any organization; other administrators only the organizations of their tenant. Any other organization gets `403 tournaments.forbidden`.

| Route | Result |
| --- | --- |
| `POST /api/admin/organizations/{organizationId}/api-keys` | `201` the key, with `key` |
| `GET /api/admin/organizations/{organizationId}/api-keys` | `200` `{ items }` |
| `POST /api/admin/organizations/{organizationId}/api-keys/{id}/revoke` | `204` |

Create:

```bash
curl -X POST https://api.example.com/api/admin/organizations/$ORG/api-keys \
  -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" \
  -d '{ "name": "WhatsApp bot", "scopes": ["tournaments:read", "results:write"] }'
```

```json
{
  "id": "7d0c…",
  "name": "WhatsApp bot",
  "prefix": "Ab12Cd34Ef56",
  "scopes": ["results:write", "tournaments:read"],
  "createdAtUtc": "2026-12-23T12:00:00Z",
  "lastUsedAtUtc": null,
  "revokedAtUtc": null,
  "key": "zhk_Ab12Cd34Ef56_…"
}
```

- `name` is required, trimmed and at most 100 characters (`400 api_keys.name_required`, `api_keys.name_too_long`). It is unique among the organization's active keys, in any case (`409 api_keys.name_taken`). A revoked key frees its name.
- `scopes` must be a non-empty subset of the scopes above, exact and lowercase (`400 api_keys.scopes_required`, `api_keys.invalid_scope`). Repeated scopes count once. They are returned in alphabetical order.
- The `Location` header points to `/api/admin/organizations/{organizationId}/api-keys/{id}`.

List: `{ items: [ { id, name, prefix, scopes, createdAtUtc, lastUsedAtUtc, revokedAtUtc, createdBy, createdByUserId } ] }`, newest first, active and revoked keys. `createdBy` is the creator's full name (their email when they have none, null when the user no longer exists). The list never carries the key or its hash.

Revoke: `204`, and the key's next call is `401`. Revoking a revoked key returns `204` again and keeps the first revocation time. An unknown id or a key of another organization gets `404 api_keys.not_found`.

## Tournaments

```bash
curl -H "X-Api-Key: $KEY" "https://api.example.com/api/integrations/v1/tournaments?status=active"
```

```json
{
  "items": [
    { "id": "3f1a…", "name": "Open Norte", "startDate": "2027-01-10", "endDate": "2027-01-12", "status": "in_progress", "sport": "padel", "modality": "doubles" }
  ]
}
```

- `status=active` (the default) lists active tournaments that are not `finished` or `cancelled`. `status=all` lists every tournament of the organization. Any other value gets `400 integrations.invalid_status_filter`.
- Items are ordered by start date, then name. `sport` and `modality` are catalog keys; `modality` is null when the tournament has none.

## Matches

```bash
curl -H "X-Api-Key: $KEY" "https://api.example.com/api/integrations/v1/tournaments/$TOURNAMENT/matches?status=pending&participant=jose%20perez"
```

```json
{
  "items": [
    {
      "matchId": "KO-R1-M1",
      "roundName": "semifinal",
      "roundOrder": 1,
      "position": 1,
      "participants": [
        { "side": "home", "name": "Pérez / Núñez", "seedRank": 1 },
        { "side": "away", "name": "Gómez / Ruiz", "seedRank": null }
      ],
      "status": "pending",
      "result": null
    }
  ]
}
```

- Lists the playable matches of the tournament's draw in draw order, whether the draw is a draft or published. Byes are never listed.
- `roundName` is a localization key (`final`, `semifinal`, `quarterfinal`, `round_of_16`, …, `matchday`). `roundOrder` is the 1-based order of the round across the whole draw. `position` is the match number within its round, or within its group in a group stage.
- `participants` lists the known sides, home first. A side that is not decided yet (for example the winner of a pending match) is absent. `side` is the value a result's `winnerSide` refers to.
- `status` is `played` when the result is `completed` (a goals draw without winner included), `walkover` or `retired`, and `pending` otherwise. `result` is the stored result (same shape as in the admin draw, with `goals` and `penalties` when recorded) or null.
- `status=pending|played|all` (default `all`), any case. Any other value gets `400 integrations.invalid_status_filter`.
- `participant` keeps the matches where a pair or member name contains the text, ignoring case and accents: `jose` finds "José Pérez".
- `404 integrations.tournament_not_found` for an unknown tournament or one of another organization. `404 draws.not_found` when the tournament has no draw.

## Recording a result

```bash
curl -X PUT "https://api.example.com/api/integrations/v1/tournaments/$TOURNAMENT/matches/KO-R1-M1/result" \
  -H "X-Api-Key: $KEY" -H "Idempotency-Key: wamid.HBgLNTQ5MTE" -H "Content-Type: application/json" \
  -d '{
        "status": "completed",
        "sets": [ { "home": 6, "away": 4 }, { "home": 7, "away": 6, "tiebreak": { "home": 7, "away": 5 } } ],
        "winnerSide": "home",
        "source": { "channel": "whatsapp", "reference": "wamid.HBgLNTQ5MTE", "reportedBy": "Juan (+54 9 11 …)" }
      }'
```

The body is the admin result body (`status`, `sets`, `winnerSide`, `courtId`, `courtName`, `scheduledAt`, `startedAt`, `finishedAt`, and `goals` and `penalties` for goals draws; see [admin draws](admin-draws.md#results)) plus `source`. A goals result:

```json
{
  "status": "completed",
  "goals": { "home": 1, "away": 1 },
  "penalties": { "home": 4, "away": 3 },
  "source": { "channel": "whatsapp", "reference": "wamid.HBgLNTQ5MTE" }
}
```

`winnerSide` may be omitted for a completed goals result: it follows the goals, then the penalties. The idempotency hash leaves out `goals` and `penalties` when they are absent, so a sets body hashes as before.

| Field | Rule |
| --- | --- |
| `source.channel` | Required: `whatsapp`, `api`, `audio` or `other`, exact and lowercase (`400 integrations.source_required`, `integrations.invalid_source_channel`). |
| `source.reference` | Optional external reference, such as a message id. At most 200 characters. |
| `source.reportedBy` | Optional reporter, such as a name or phone. At most 200 characters (`400 integrations.source_too_long`). |

The result is recorded through the same path as the admin endpoint: same score rules, same locks, same court rules, same concurrency check. The winner advances in the bracket, and the public page shows the result. The result stores its origin: the API key, the channel, the reference and the reporter. Results recorded in the back office store channel `admin` and the user.

Response `200`:

```json
{
  "match": { "matchId": "KO-R1-M1", "roundName": "semifinal", "roundOrder": 1, "position": 1, "participants": [ … ], "status": "played", "result": { "status": "completed", "sets": [ … ], "winnerSide": "home", "courtName": null, "scheduledAt": null, "startedAt": null, "finishedAt": null } },
  "nextMatch": { "matchId": "KO-R2-M1", "roundName": "final", "roundOrder": 2, "position": 1, "participants": [ { "side": "home", "name": "Pérez / Núñez", "seedRank": 1 } ], "status": "pending", "result": null }
}
```

`nextMatch` is the match the winner feeds, or null when there is none (the final).

Errors, besides authentication, scopes and rate limits:

| Status | Code |
| --- | --- |
| `400` | `integrations.idempotency_key_required`, `integrations.idempotency_key_invalid`, `integrations.source_required`, `integrations.invalid_source_channel`, `integrations.source_too_long`, `draws.results.*` (invalid score), `draws.results.invalid_court` |
| `404` | `integrations.tournament_not_found`, `draws.not_found`, `draws.results.unknown_match` |
| `409` | `integrations.idempotency_key_reused`, `integrations.idempotency_in_progress`, `draws.results.bye_match`, `draws.results.participants_pending`, `draws.results.locked_by_next_match`, `draws.concurrent_modification` |

### Idempotency

`Idempotency-Key` is required on every result write. Use a value that identifies the report, such as the WhatsApp message id. It must be printable ASCII without spaces and at most 255 characters.

- Keys are scoped to the API key. Two keys can use the same value without interfering.
- The request hash covers the tournament, the match and the whole body, `source` included. Property order and whitespace do not matter.
- The first successful response is kept for 24 hours. The same key with the same request returns that response again, with the header `Idempotent-Replayed: true`, and writes nothing, even if the draw changed in the meantime.
- The same key with another request (other match, score or source) gets `409 integrations.idempotency_key_reused`.
- While the first request is still running, the same key gets `409 integrations.idempotency_in_progress`. Retry after a moment.
- A request that fails (validation, rules, conflict) does not keep its key, so the corrected request can reuse it.
- A request that never finished (for example, the server stopped) blocks its key for 2 minutes; then a retry with the same request takes it over.

## Rate limits

- Each API key may make `Security:IntegrationPermitLimit` calls (default 60) per `Security:WindowSeconds` (default 60). Beyond that the answer is `429 integrations.rate_limited` with `Retry-After` in seconds, and the endpoint does not run.
- The limit counts only authenticated calls, so nobody can use up another organization's key by sending its prefix.
- Every request, including refused keys, also counts toward the global per-IP limit (`Security:GlobalPermitLimit`, default 300 per window), which answers `429` without a body.
