# Monorepo unification

Unify the Zonar Hub front end (Incoders-Tools/zonar-hub) and back end (Incoders-Tools/zonar-hub-api) into one repository and one local folder, and rewrite the README for humans.
Branch `chore/monorepo-unification` from the API `dev`; the API repository becomes the monorepo and is renamed `zonar-hub`.

## Specs

- **S1** "unificar lo que hoy se encuentra en este workspace que es el front end de zonar hub y el backend. Me gustaria hacer un mono repo o un repo que incluya ambas capas, para simplificar el trabajo."
- **S2** "eso conllevaria tambien unificar el repositorio en github." User decisions: "Convertir zonar-hub-api en zonar-hub (Recomendado)"; old front repo: "Eliminarlo de GitHub".
- **S3** Layout: "web/ y api/ (Recomendado)". History: "Sí, historial completo (Recomendado)".
- **S4** "mejoremos todo el readme enfocado en humanos y la descripcion del proyecto sin ser muy tecnicos. Indiquemos lo que es el producto que es un Builder Zone de torneos deportivos. Actualmente nos enfocamos en gestion de torneos de padel, tenis, futbol y deportes similares pero tranquilamente puede servir para armar torneos de poker tambien por ejemplo. Torneos de cartas, de todo tiempo siempre y cuando se definan las reglas."
- **S5** "objetivo inmediato unificar el producto en un solo repo, una sola carpeta en local y todo lo demas una vez eso debemos eliminarlo. Si existen temps asociados tambien"

## Tasks

| ID | Spec | Task | Route | Commit |
| --- | --- | --- | --- | --- |
| [x] T1 | S1, S3 | Move the API into `api/` (keep `supabase/`, workflows and LICENSE at the root) | inline | 98720de |
| [x] T2 | S1, S3 | Merge the front history (dev + main-only bug form) into `web/`, keeping local uncommitted notes | inline | 6e03b2c, 9910b08, f7b6653 |
| [x] T3 | S1 | One CI for both layers: `web-build-test` job and aggregate `ci-gate`; required checks unchanged | inline | bd98450 |
| [ ] T4 | S4 | Human-facing root README, root AGENTS.md, repository description; app docs point to the new paths | inline | |
| [ ] T5 | S1 | Local verification: API build/tests, planner tests, web tests and production build | inline | |
| [ ] T6 | S2 | GitHub: rename front repo, rename API repo to `zonar-hub`, push, PR to `dev`, merge on green `ci-gate`, transfer front issues | inline | |
| [ ] T7 | S2 | Delete the old front repo on GitHub (explicit owner approval and `delete_repo` scope required) | inline | |
| [ ] T8 | S5 | One local folder `R:\repositories\incoders\zonar-hub`; delete `zonar-hub-api`, old `zonar-hub`, `zonar-hub-workspace` and temps; update launcher | inline | |

## Log

- **L1** (2026-12-17, user request verbatim): "Tenemos el objetivo de unificar lo que hoy se encuentra en este workspace que es el front end de zonar hub y el backend. Me gustaria hacer un mono repo o un repo que incluya ambas capas, para simplificar el trabajo. Ademas, eso conllevaria tambien unificar el repositorio en github. Y ademas mejoremos todo el readme enfocado en humanos y la descripcion del proyecto sin ser muy tecnicos. Indiquemos lo que es el producto que es un Builder Zone de torneos deportivos. Actualmente nos enfocamos en gestion de torneos de padel, tenis, futbol y deportes similares pero tranquilamente puede servir para armar torneos de poker tambien por ejemplo. Torneos de cartas, de todo tiempo siempre y cuando se definan las reglas. ASi que objetivo inmediato unificar el producto en un solo repo, una sola carpeta en local y todo lo demas una vez eso debemos eliminarlo. Si existen temps asociados tambien"
- **L2** (2026-12-17, user decisions): repository "Convertir zonar-hub-api en zonar-hub (Recomendado)"; old front repo "Eliminarlo de GitHub"; layout "web/ y api/ (Recomendado)"; history "Sí, historial completo (Recomendado)".
- **L3** (2026-12-17, evidence + parent decision): `C:\repositories` is a junction to `R:\repositories`, so there is one local copy. Every front and API branch is merged into `dev` except front `main` commit a78ab5a (bug issue form). The API repository holds non-copyable delivery state: environment `supabase-production` (secret `SUPABASE_DB_URL`), `main` protection (build-test, database-migrations, migration-planner-tests, promotion-policy) and `deploy-supabase-migrations.yml`. `supabase/` stays at the repository root because the deploy planner, its CA path guard and its tests resolve paths from the root; moving it would touch security guards for no benefit. The front has 2 open issues to transfer before deletion; the gh token lacks `delete_repo`. No Zonar temp directories exist under `%TEMP%`; `C:\shortcuts\run-zonar-hub-all.bat` points to both old folders.
- **L4** (2026-12-17, evidence): T1-T3 committed. `git log --follow` keeps per-file history under `web/` and `api/`. Planner suite: 163 pass, 1 skipped, 1 failure (`test_script_entry_point_exit_code_and_output_hide_the_secret`) that also fails on the untouched base: the machine sets a user-level `PGSERVICEFILE`, which the guard rejects before checking `sslmode`. The two workspace notes (GitHub account profiles, shared DB audit access) describe this workstation only, so they stay out of the public repository and are kept in Engram (`config/zonar-hub-local-workstation`).
