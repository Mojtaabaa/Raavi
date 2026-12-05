# AI Handoff API

Tenant host only. Cookie session or Bearer (see `API_CONVENTIONS.md`). Base path: `/api/v1/handoff`.

Client-side workflow only: the API stores **destinations** and **user preferences**. It never accepts page content, clipboard payloads, or calls to external AI sites.

The SPA calls `GET /config` when the handoff dialog opens (cached `maxContentLength`) and may call Prompt Hub `POST /prompts/{id}/render` for optional instructions. Only Prompt Hub contexts that match the surface are offered in the dialog (see `docs/architecture/AI_HANDOFF.md` § Prompt Hub in the handoff dialog).

## Member endpoints

| Method | Path | Auth | Response |
|---|---|---|---|
| GET | `/providers` | Authenticated user | Enabled destinations (installation defaults merged with workspace overrides by `name`, ordered by `sortOrder`) |
| GET | `/config` | Authenticated user | `{ maxContentLength: number }` |
| GET | `/preferences` | Authenticated user | `HandoffUserPreferenceDto` |
| PUT | `/preferences` | Authenticated user | Same dto; `preferredProviderId` / `lastProviderId` must reference an **enabled** destination |

### Provider object (member list)

| Field | Notes |
|---|---|
| `id` | Stable for installation seeds (derived from `name`); workspace rows use SQL ids |
| `name` | Internal key (e.g. `chatgpt`) |
| `displayName`, `description`, `baseUrl`, `icon` | Shown in UI; `baseUrl` must be http(s) |
| `isEnabled`, `sortOrder`, `isDefault`, `openMode` | `openMode` is `NewTab` today |
| `isInstallationDefault` | `true` when the row comes from installation config, not SQL |

## Administrator endpoints

| Method | Path | Auth | Notes |
|---|---|---|---|
| GET | `/admin/providers` | Tenant administrator | Same merge as members but **includes disabled** workspace rows and all installation defaults (read-only in UI) |
| POST | `/admin/providers` | Tenant administrator | Create workspace override; duplicate `name` → `409` |
| PUT | `/admin/providers/reorder` | Tenant administrator | Body `{ orderedIds: guid[] }` — **workspace row ids only**, in desired order; sets `sortOrder` to `1..n` |
| PUT | `/admin/providers/{id}` | Tenant administrator | Full update; unknown id → `404` |
| DELETE | `/admin/providers/{id}` | Tenant administrator | Removes workspace row only (`404` for other tenants / missing rows) |

Members receive `403` on `/admin/*`.

### Override semantics

A workspace row with the same `name` as an installation default replaces that default in member/admin merged lists. To customize a built-in destination, create a tenant provider with the same internal `name`.

## Errors (representative)

| Code | When |
|---|---|
| `handoff.provider_not_found` | Unknown provider id |
| `handoff.provider_duplicate` | Duplicate `name` on create/update |
| `handoff.provider_invalid` | Preference points to missing/disabled provider |
| `handoff.url_invalid` | Non http(s) `baseUrl` |
| `handoff.reorder_invalid` | Duplicate ids in reorder body |
| `handoff.prompt_too_long` | `defaultPrompt` over 8000 chars |

## Tests

`dotnet test Raavi.slnx --filter FullyQualifiedName~AiHandoff`

Architecture: `docs/architecture/AI_HANDOFF.md`.