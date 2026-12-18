# Zonar Hub Agent Contract

Zonar Hub is one product in one repository. Each application keeps its own contract; read the one for the folder you change.

| Folder | Contract |
| --- | --- |
| `web/` | [`web/AGENTS.md`](web/AGENTS.md), then `web/.github/` and `web/docs/` |
| `api/` | [`api/AGENTS.md`](api/AGENTS.md), then `api/.github/` and `api/docs/` |
| `supabase/` | [`supabase/README-migration-delivery.md`](supabase/README-migration-delivery.md); migrations follow the API contract |

## Repository-wide rules

- Paths inside an application contract are relative to that application's folder.
- A change that spans both applications is one branch and one pull request; record cross-cutting work notes in `odd/tasks/`.
- CI lives only in the repository-level `.github/workflows/`. Merge a pull request only when `ci-gate` is green on its head commit.
- `supabase/`, `.github/workflows/` and `LICENSE` stay at the repository root: the migration deploy planner and its tests resolve their paths from the root.
- Pull requests target `dev`; only `dev` is promoted to `main`, and that promotion applies pending database migrations to production.
- Never commit secrets. Local settings go in the gitignored `web/.env` and `api/.env`.
