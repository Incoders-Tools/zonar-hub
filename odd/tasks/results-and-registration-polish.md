# Results entry, integration API and registration polish

Owner's review after the public registrations delivery (2026-12-23). The match scheduling feature
(`odd/tasks/match-scheduling.md`) comes after this one (owner decision L3).
Branch per slice from `dev` → PR into `dev` → promotion to `main`; Railway deploys `main` automatically after CI.

## Specs

- **S1** Confirmed pairs page: "La UI de parejas confirmadas parece estar todavia antigua, quiza debamos mejorarla siguiendo la estetica que implementamos en torneos?"
- **S2** Results: "Actualmente no contamos con la posibilidad de cargar los resultados de torneos y que eso vaya actualizando la grilla? Eso debe existir, debemos poder actualizarlo tanto de la grilla como de alguna pantalla adecuada. Y debe existir una API lo suficientemente robusta como para en un futuro recibir esto desde audios o mensajes desde un bot de whatsapp al que le van a hablar y hablaria con nuestra api para registrar la info y que automaticamente impacte la pagina publica del sitio y el sitema (la db)."
- **S3** Players form: "El abm de jugadores puede reducir el espacio vertical usando 2 columnas para los campos en vez de una sola"
- **S4** Gender: "El genero mixto no debe existir ahi en todo caso debe ser dama, caballeros, sin definir (En argentina existen los generos no binarios y demas)."
- **S5** Share image: "La vista previa del share tournament el primero parace relativamente mejorado en cuanto al error de antes aunque sigue teniendo algo raro (quiza es el estilo asi puede quedar bueno que aparezca una cancha en caso de ser padel) pero las otras indican el theme en texto" (screenshots: orange background shows "Court Sunset", blue shows "Blue Gradient" written over the facts; the Zonar Hub background shows court lines)
- **S6** Tournament form: "En ABM de torneos desalineados estos campos uno parece mas width que otro" (screenshot: "Conjunto de reglas" select and "Máximo de parejas" input differ in size)
- **S7** Public registration defaults: "Cuando el torneo define genero, en la inscripcion publica por defecto tiene que estar cargado ese genero y esa categoria."
- **S8** Contact email step: "En el step email de contacto propongamos seleccionar 1 de los 2 que se cargaron en el alta de jugador, o de lo contrario escribir uno nuevo, pero por defecto alguno de los dos deberia servir, usemos los selectores tipo cards grandes que incorporamos hace poco. Sin tanto radius."

## Tasks

- [x] T1 (S4) API: gender scopes and "Sin definir"; eligibility for unspecified players with admin review; migration — worker R5-GENDER — commit: see L4
- [x] T2 (S2) API: organization API keys and the integration API v1 for results (auth, scopes, idempotency, audit, rate limit); migration — worker R5-INTEGRATION — commit: see L4
- [x] T3 (S2) Web: tournament results screen, discoverable result entry in the draw, API keys admin UI — worker R5-RESULTS — commit: see L4
- [x] T4 (S1, S7, S8, S4 public) Web public: confirmed pairs redesign, wizard defaults from the tournament, contact email option cards, gender options — worker R5-PUBLIC — commit: see L4
- [x] T5 (S3, S5, S6, S4 admin) Web admin: players form in two columns, tournament form field alignment, share backgrounds without baked text and a court overlay for padel, gender options in admin forms — worker R5-ADMIN — commit: see L4

## Contracts (decision L3)

### Genders (T1 ↔ T4, T5)
- Gender DTO (`GET /api/catalog/genders`, `/api/admin/genders`) gains `appliesToPlayers: boolean` and `appliesToTournaments: boolean`.
- Seeds: Damas (`female`, both), Caballeros (`male`, both), Mixto (`mixed`, tournaments only), Sin definir (`unspecified`, players only). Players pick from `appliesToPlayers`, tournaments from `appliesToTournaments`.
- Eligibility: a player with gender `unspecified` may register in tournaments with no gender or `mixed`; in `female`/`male` tournaments the registration is accepted as Pending (never auto-confirmed) and flagged. A player with no gender at all keeps today's strict rule.
- Registration DTO (admin) gains `requiresGenderReview: boolean`. The admin can confirm it like any pending registration.

### API keys and integration API v1 (T2 ↔ T3)
- Admin (AdminOrAbove + organization access):
  - `POST /api/admin/organizations/{organizationId}/api-keys` body `{ name, scopes }` → 201 `{ id, name, prefix, scopes, createdAtUtc, lastUsedAtUtc: null, revokedAtUtc: null, key }` — `key` is returned only here.
  - `GET /api/admin/organizations/{organizationId}/api-keys` → `{ items: [ { id, name, prefix, scopes, createdAtUtc, lastUsedAtUtc, revokedAtUtc, createdBy } ] }` (never the key).
  - `POST /api/admin/organizations/{organizationId}/api-keys/{id}/revoke` → 204, idempotent.
  - Scopes: `tournaments:read`, `results:write`.
- Integration (`/api/integrations/v1`), header `X-Api-Key: <key>`; key format `zhk_<prefix>_<secret>`; stored hashed; unknown or revoked key → 401; missing scope → 403; everything limited to the key's organization; rate limited per key; each call updates `lastUsedAtUtc`.
  - `GET /tournaments?status=active|all` → tournaments of the organization (id, name, dates, status, sport, modality).
  - `GET /tournaments/{tournamentId}/matches?status=pending|played|all&participant=<text>` → `{ items: [ { matchId, roundName, roundOrder, position, participants: [ { name, seedRank } ], status, result } ] }`; `participant` matches names ignoring case and accents.
  - `PUT /tournaments/{tournamentId}/matches/{matchId}/result` with header `Idempotency-Key` (required) and the admin result body plus `source: { channel: "whatsapp" | "api" | "audio" | "other", reference?: string, reportedBy?: string }` → 200 with the updated match and, when it exists, the next match it feeds. Replaying the same key with the same body returns the first response; with a different body → 409.
  - Every recorded result stores its origin (admin user or API key, channel, reference) for audit.

## Log

- **L1** (user, original request) "Mejoro considerablemente la UI de torneos. 2. La UI de parejas confirmadas parece estar todavia antigua, quiza debamos mejorarla siguiendo la estetica que implementamos en torneos? 3. Actualmente no contamos con la posibilidad de cargar los resultados de torneos y que eso vaya actualizando la grilla? Eso debe existir, debemos poder actualizarlo tanto de la grilla como de alguna pantalla adecuada. Y debe existir una API lo suficientemente robusta como para en un futuro recibir esto desde audios o mensajes desde un bot de whatsapp al que le van a hablar y hablaria con nuestra api para registrar la info y que automaticamente impacte la pagina publica del sitio y el sitema (la db). 4. El abm de jugadores puede reducir el espacio vertical usando 2 columnas para los campos en vez de una sola [screenshot] 5. El genero mixto no debe existir ahi en todo caso debe ser dama, caballeros, sin definir (En argentina existen los generos no binarios y demas). 6. La vista previa del share tournament el primero parace relativamente mejorado en cuanto al error de antes aunque sigue teniendo algo raro (quiza es el estilo asi puede quedar bueno que aparezca una cancha en caso de ser padel) pero las otras indican el theme en texto mira [screenshots] la primera no: [screenshot] 7. En ABM de torneos desalineados estos campos uno parece mas width que otro [screenshot] 8. Cuando el torneo define genero, en la inscripcion publica por defecto tiene que estar cargado ese genero y esa categoria. 9. En el step email de contacto propongamos seleccionar 1 de los 2 que se cargaron en el alta de jugador, o de lo contrario escribir uno nuevo, pero por defecto alguno de los dos deberia servir, usemos los selectores tipo cards grandes que incorporamos hace poco. Sin tanto radius."
- **L2** (evidence) Result entry already exists: `PUT /api/admin/tournaments/{id}/draw/matches/{matchId}/result` and the planner's match-result dialog, opened by clicking a match of a SAVED draw (`canEnterResults = draw != null && !isPreview`), with nothing telling the user the match is clickable. The share backgrounds' "Court Sunset"/"Blue Gradient" text is baked into the mock flyer images (`core/services/content.service.ts` `svgPlaceholder(..., 'Court Sunset')`).
- **L3** (user decisions) Gender: "Jugador sin Mixto; torneo lo mantiene (Recomendado)". Unspecified: "Libres y Mixtos; Damas/Caballeros con aprobación". Bot auth: "Claves de API por organización (Recomendado)". Order: "Este lote primero, cronograma después (Recomendado)". The parent fixed the contracts above so API and web run in parallel.
- **L4** (evidence) Five workers in isolated worktrees, integrated on `feature/results-and-registration-polish`: `feat(api)` T1 (migration `20261224024632_AddGenderScopesAndRegistrationGenderReview`: gender scopes, `unspecified` row, mixed players moved to unspecified, `requires_gender_review`), `feat(api)` T2 (migration `20261224030119_AddIntegrationApiKeys`: API keys, idempotency records, result origin; `/api/integrations/v1`; `MatchResultRecorder` shared with the admin endpoint; extra additive fields `participants[].side` and `createdByUserId`), `feat(web)` T3 (result affordance in saved draws, `/admin/results`, `/admin/system/integrations`), `feat(web)` T4 (confirmed pairs redesign, wizard defaults, contact email cards with `radius="compact"`), `feat(web)` T5 (two-column player form, `--zh-control-*` tokens, share court lines for padel, gender scopes in admin forms, review badge). Integration fixes: the API-keys migration test now follows the gender migration; the web gender model/repository conflict resolved with the key-based fallback; the date input uses the control tokens; eligibility slots refuse players-only genders; the new `gender_not_allowed` codes are translated. Independent verification of the API: PASS WITH NOTES (production has only male/female/mixed genders, so the `unspecified` insert cannot collide; idempotency rows of idle keys are not purged globally; a failed response save can allow a re-record after 2 minutes). Integrated checks before the last two fixes: API 3207 tests, no pending model changes, web 1887 tests, build OK.
