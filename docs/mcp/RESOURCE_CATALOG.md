# Resource catalog

Resources are **read-only**; authorization enforced by underlying API (URI is not a capability).

## Phase 1

| URI | Source | MIME |
|-----|--------|------|
| `raavi://spaces/{spaceKey}` | `GET /spaces/{key}` | `application/json` |
| `raavi://spaces/{spaceKey}/tree` | `GET /spaces/{key}/tree` | `application/json` |
| `raavi://pages/{pageId}` | `GET /content/{id}` (metadata + links) | `application/json` |
| `raavi://pages/{pageId}/text` | content body → extracted text | `text/plain` |

## Phase 3+

| URI | Notes |
|-----|-------|
| `raavi://user/profile` | `GET /account/…` identity routes |
| `raavi://user/tasks` | `GET /tasks/mine` |
| `raavi://tasks/{taskId}` | `GET /tasks/{id}` |

## Deferred

`raavi://decisions/*`, `raavi://projects/*` until domain models exist.

Large bodies: truncate with `?maxChars=` on read or point to `get_page` tool.