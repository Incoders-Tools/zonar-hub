# Data dictionary

Which tables to keep when the database moves to another engine, host or provider.
The model is the source of truth: every entity carries the `ZonarHub:DataClass` annotation, and a test fails when this table and the model disagree.

## Data classes

| Class | Meaning | On migration |
| --- | --- | --- |
| `System` | Fixed catalogs that move with the system. The model seeds them (`HasData`), so every provider's migrations create them. | Preserve: re-created by the migrations; copy rows only if they were edited at run time. |
| `Configuration` | Settings edited at run time. | Preserve: copy the rows. |
| `Tenant` | Data created by tenants and their users. | Do not preserve while the product has no real customers; copy it once it does. |
| `Audit` | Impersonation sessions and their append-only audit trail. | Do not preserve while the product has no real customers; copy it once it does. |

## Tables

Columns: table, data class, seeded by (`HasData` = model seed, `API` = written by the API at run time), preserve on migration, notes.

| Table | Data class | Seeded by | Preserve on migration | Notes |
| --- | --- | --- | --- | --- |
| `sports` | System | HasData | yes | 5 sports; `modality_ids` is a JSON array stored as text, primary modality first (padel and pickleball: doubles, single; tenis: single, doubles; futbol and rugby: teams). `scoring_kind` (`sets` default, `goals`) is the default scoring of the sport's draws: futbol and rugby `goals`, the rest `sets`. |
| `genders` | System | HasData | yes | 4 genders. `applies_to_players` and `applies_to_tournaments` scope them: `male` and `female` both, `mixed` tournaments only, `unspecified` ("Sin definir") players only. A gender added at run time defaults to both. |
| `categories` | System | HasData | yes | 8 categories; `promotional` is inactive. |
| `tournament_modalities` | System | HasData | yes | 3 modalities. |
| `tournament_statuses` | System | HasData | yes | 4 statuses. |
| `plans` | System | HasData | yes | Organization plans (migration `AddPlans`); `key` is unique. `max_tournaments_per_month` is the most non-cancelled tournaments an organization may have in one calendar month (null is unlimited). Seeded: `initial` ("Inicial", 1). |
| `tournament_rules` | System | HasData | yes | 3 rule sets; `name_es`, `name_en`, `name_pt` are the localized names and `name` is the fallback when the reader's locale has none. |
| `roles` | System | HasData | yes | 6 system roles. |
| `system_modules` | System | HasData | yes | 4 permission modules. |
| `system_tools` | System | HasData | yes | 26 tools; `key` is the alternate key referenced by permissions. `is_system_admin_only` tools (including `tournament-modalities` and `plans`) are never granted to other roles, even by stored permissions. |
| `email_templates` | System | HasData | yes | 7 templates; administrators can edit them, so copy edited rows. |
| `system_settings` | Configuration | API | yes | `owner_scope_key` (`lower(key)\|scope\|tenant id or empty\|user id or empty`) is unique. |
| `tenants` | Tenant | API | no | |
| `users` | Tenant | API | no | Holds password hashes and tokens. |
| `organizations` | Tenant | API | no | `plan_id` (migration `AddPlans`) is the organization's plan, a required foreign key to `plans`; its column default is the `initial` plan, which the migration assigned to every existing organization and the API gives every new one. |
| `user_organization_assignments` | Tenant | API | no | |
| `user_organization_permissions` | Tenant | API | no | `tool_key` references `system_tools.key`. |
| `organization_sports` | Tenant | API | no | |
| `tenant_sports` | Tenant | API | no | |
| `complexes` | Tenant | API | no | |
| `courts` | Tenant | API | no | |
| `court_sports` | Tenant | API | no | |
| `tournaments` | Tenant | API | no | `selected_court_ids` is a JSON array stored as text. `registrations_closed` (false by default) and `registrations_closed_at_utc` (null while open) are the organizer's manual close, written only by the close and reopen endpoints. `category_tolerance` (0 to 3) is the levels a player's category may differ in eligibility; migration `AddCategoryToleranceAndPlayerApproval` set existing rows to 0. `team_min_members` and `team_max_members` (migration `AddTeams`, null when a bound does not restrict) are the team size of a teams-modality tournament (1 to 50, min not above max); the API stores them as null for any other modality. `match_duration_minutes` (migration `AddMatchScheduling`, which set existing rows to 90) is the fixed duration of every scheduled match, 15 to 300 minutes. |
| `players` | Tenant | API | no | `email` is stored lowercase. `status` is `active`, `pending_approval` (typed on the public registration form) or `rejected`; `pending_since_utc` is set only while `pending_approval`. Migration `AddCategoryToleranceAndPlayerApproval` made existing rows `active`. |
| `teams` | Tenant | API | no | Teams of players of an organization for one sport (migration `AddTeams`). `name_normalized` (trimmed lowercase name) is unique per organization and sport. `status` is `active`, `pending_approval` (created on the public registration form) or `rejected`; `pending_since_utc` is set only while `pending_approval`. `captain_player_id` is one of the members or null. |
| `team_members` | Tenant | API | no | The players of a team (key `team_id`, `player_id`), `position` 1-based in the team's order. A player may be in several teams. |
| `tournament_eligibility_profiles` | Tenant | API | no | `name_normalized` (lowercase name) is unique per organization. |
| `tournament_eligibility_profile_slots` | Tenant | API | no | |
| `tournament_registrations` | Tenant | API | no | `is_active` and `revision` are set by the API; `revision` is a concurrency token. `seed_rank` (null when unseeded) is set only on confirmed registrations and cleared by the API when one leaves the confirmed status. `requires_gender_review` is set by the API when an `unspecified` player joins a `female` or `male` slot and cleared on confirmation. `availability` (migration `AddRegistrationAvailability`) is a JSON document stored as text, `{"kind":"available"|"unavailable","windows":[{"date":"yyyy-MM-dd","start":"HH:mm","end":"HH:mm"}]}`, null when not given; the API validates it against the tournament dates. `team_id` (migration `AddTeams`) is the registered team of a teams tournament, whose members at registration time are the participants; null for players, and set null when the team is deleted (only teams without pending, confirmed or waitlisted registrations can be). |
| `tournament_registration_participants` | Tenant | API | no | `active_tournament_id` is the tournament while the registration is active, otherwise null. |
| `tournament_draws` | Tenant | API | no | `options`, `request` and `structure` are JSON stored as text; `revision` is a concurrency token. A participant of `request` and `structure` carries `registrationId`, the registration it was imported from (null when none; absent in documents stored before match scheduling, read as null). Their `scoring` is `{ bestOf, thirdSetSuperTiebreak, kind }`; `kind` (`sets`, `goals`) is absent in documents stored before goals scoring and read as `sets`. |
| `tournament_draw_match_results` | Tenant | API | no | `sets` is JSON stored as text (`[]` for goals draws). `home_goals`, `away_goals`, `home_penalties` and `away_penalties` are the goals and the deciding penalties of goals draws; null for sets results and results stored before them. `origin_channel` (`admin`, `whatsapp`, `api`, `audio`, `other`), `origin_user_id` (admin), `origin_api_key_id` (integration), `origin_reference` and `origin_reported_by` record who recorded the current result; they are audit references without foreign keys and null for results recorded before the integration API. |
| `tournament_court_slots` | Tenant | API | no | Court slots of a tournament (migration `AddMatchScheduling`): the days and hours (`date`, `start_time`, `end_time`, tournament-local wall-clock times) each court (`court_id`) can host matches. The API keeps them on the tournament's courts and days, with `start_time` before `end_time` and no overlap on one court and date; deleted with their tournament or court. |
| `tournament_match_schedules` | Tenant | API | no | Court and time of one draw match (key `tournament_id`, `match_id`; migration `AddMatchScheduling`): `court_id`, `date`, `start_time`, `end_time` (tournament-local; the end is the start plus the match duration it was placed with), `locked` (kept when the schedule is generated again) and `updated_at_utc`. Saving a draft draw deletes the rows of matches its structure lacks or that are byes, and deleting the draft deletes them all, in the same transaction; recording results never changes them. Deleted with their tournament or court. |
| `organization_api_keys` | Tenant | API | no | Integration API keys. Holds only `secret_hash` (lowercase hexadecimal SHA-256 of the full key), never the key. `prefix` is the public part, unique. `active_name_normalized` (lowercase name while active, null once revoked) is unique per organization. `scopes` is space-separated. `last_used_at_utc` is written at most once per minute. |
| `integration_idempotency_records` | Tenant | API | no | One row per API key and `Idempotency-Key` of an integration write: `request_hash` and, once completed, `status_code` and `response_json`. Kept 24 hours (`expires_at_utc`); expired rows of a key are deleted on its next reservation. |
| `impersonation_sessions` | Audit | API | no | |
| `impersonation_audit` | Audit | API | no | Append-only. |

The legacy `registrations` table of the former SQL schema is not part of the model.
