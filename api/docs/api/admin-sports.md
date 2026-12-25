# Admin sports API

The global sports catalog. Every route requires the `AdminOrAbove` policy.
Code: `ZonarHub.ApiService/Endpoints/Admin/Catalog/Sports/MapSportsEndpoints.cs`, `ZonarHub.Application/Features/Sports/`, `ZonarHub.Domain/Sports/`.

| Route | Result |
| --- | --- |
| `GET /api/admin/sports?name=&isActive=&page=&pageSize=` | `200` page of `Sport` |
| `GET /api/admin/sports/{id}` | `200 Sport`, `404 sports.not_found` |
| `POST /api/admin/sports` | `201 Sport`, `400`, `409 sports.key_exists` |
| `PUT /api/admin/sports/{id}` | `200 Sport`, `400`, `404 sports.not_found` |
| `DELETE /api/admin/sports/{id}` | `204`, `404 sports.not_found` |

## Sport

```json
{
  "id": "293aabec-31db-4f5a-9e22-8eb218f4d11a",
  "name": "Futbol",
  "key": "futbol",
  "icon": "⚽",
  "iconSource": "unicode",
  "modalityIds": ["550e8400-e29b-41d4-a716-446655440003"],
  "isActive": true,
  "sortOrder": 3,
  "createdAt": "2026-12-19T00:00:00Z",
  "updatedAt": "2026-12-19T00:00:00Z",
  "scoringKind": "goals"
}
```

## Scoring kind

`scoringKind` is how the sport's draws score their matches by default: `sets` or `goals` (see [admin draws](admin-draws.md#scoring-kind)). A draw request without a scoring kind takes the tournament sport's.

- Create and update accept an optional `scoringKind`, exact and lowercase. A create without it stores `sets`; an update without it keeps the stored kind.
- Any other value is `400 sports.invalid_scoring_kind`, and nothing is written.
- The catalog seeds `futbol` and `rugby` as `goals` and every other sport as `sets`; migration `AddGoalScoring` set the stored sports the same way (by key).
- The organization and tenant sport lists (`GET /api/admin/organizations/{organizationId}/sports`, `GET /api/admin/tenants/{tenantId}/sports`) carry `scoringKind` on each item too.
