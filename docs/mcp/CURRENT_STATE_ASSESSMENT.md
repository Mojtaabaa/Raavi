# Current state assessment (Phase 0)

**Date:** 2026-11-28  
**Scope:** Map proposed MCP capabilities to existing Raavi implementation. No new business features assumed until verified in code.

## Architecture summary

| Area | Finding |
|------|---------|
| Hosts | `Raavi.Api` (tenant + system), `Raavi.Workers`, collaboration server (Node), SPA |
| Modules | Wiki, Identity, Tenancy, AI, Integrations, Migration — modular monolith (ADR-002) |
| Public API | `/api/v1/*` on tenant host; OpenAPI `/openapi/v1.json` (ADR-021) |
| Auth (tenant) | Cookie session + **PAT Bearer** (`PersonalAccessTokenAuthenticationHandler`); no MCP OAuth yet |
| Auth (system) | System API keys — **not** for MCP user tools |
| Authorization | `WikiAuthorizer` / `IPermissionEvaluator`; invisible content → **404** |
| Tenant | Resolved from host; never from client-supplied `tenantId` |
| AI/RAG | `RagService`, `GET/POST /ai/search`, `POST /ai/ask`, `IViewableContentFilter` |
| Prompts | Prompt Hub `Raavi.AI/PromptHub` (ADR-052) |
| Audit | `audit` schema, activity log; no MCP-specific audit yet |
| Health | `/health/live`, `/health/ready`, `/health/status` (ADR-048) |
| Rate limit | Login, discovery, public docs, share links — **no global MCP rate limit** yet |

## Capability mapping

| MCP Capability | Existing implementation | Reuse strategy | Required changes |
|---|---|---|---|
| **search_pages** | `GET /api/v1/ai/search`, `GET /api/v1/spaces/{key}/search`, label search | Call `ai/search` (ACL-filtered RAG chunks + keyword) | MCP tool wrapper; result caps |
| **ask_raavi** | `POST /api/v1/ai/ask` | Direct REST | Same; respect AI enabled + quotas |
| **get_page** | `GET /api/v1/content/{id}` | Direct REST | Expose `text`/`html` via client-side doc→text or `GET …/render` if used |
| **get_page_summary** | `POST /api/v1/ai/pages/{id}/summary` | Direct REST | AI must be on |
| **get_page_tree** | `GET /api/v1/spaces/{key}/tree` | Direct REST | Pagination via `parentId` |
| **get_space_info** | `GET /api/v1/spaces/{key}` | Direct REST | — |
| **get_related_pages** | `GET /api/v1/content/{id}/relationships`, `GET /api/v1/ai/pages/{id}/related` | Relationships API + optional RAG related | Two tools or one with `mode` |
| **get_page_history** | `GET /api/v1/content/{id}/versions` | Direct REST | — |
| **compare_page_versions** | `GET /api/v1/content/{id}/diff?from=&to=` | Direct REST | — |
| **create_page** | `POST /api/v1/spaces/{key}/content` | REST after **Phase 2 approval** | Approval store + UI |
| **update_page** | `PUT /api/v1/content/{id}` + If-Match | REST after approval | Same |
| **append_to_page** | No single endpoint | Compose read + merge body in Prepare | New thin helper or client merge in Prepare only |
| **move_page** | `POST /api/v1/content/{id}/move` | Approval + REST | Phase 2 |
| **add_page_label** | `POST /api/v1/content/{id}/labels` | Approval + REST | Phase 2 |
| **search_tasks** | `GET /api/v1/spaces/{key}/tasks?…` | Direct REST | Phase 3 |
| **get_task** | `GET /api/v1/tasks/{id}` | Direct REST | Phase 3 |
| **get_my_tasks** | `GET /api/v1/tasks/mine`, `tasks/mine/inbox` | Direct REST | Phase 3 |
| **get_task_subtasks** | `GET /api/v1/tasks/{id}/children` | Direct REST | Phase 3 |
| **get_task_time_entries** | `GET /api/v1/tasks/{id}/time` | Direct REST | Phase 3 (`get_task_time_entries`) |
| **get_task_dependencies** | `GET /api/v1/tasks/{id}/dependencies` | Direct REST | Phase 3 |
| **get_task_workload** | `GET /api/v1/spaces/{key}/workload` | Direct REST | Phase 3 |
| **create/update/assign/status/comment/time tasks** | TaskEndpoints + transitions | Approval + REST | Phase 3 |
| **get_calendar_events** | `GET /api/v1/calendar/occurrences` | Direct REST | Phase 3 |
| **get_my_schedule** | Same + preferences | Direct REST | Phase 3 |
| **check_availability** | `POST /api/v1/calendar/scheduling-assistant` | Direct REST | Phase 3 |
| **get_meeting_details** | `GET /api/v1/calendar/events/{id}` | Direct REST | Phase 3 |
| **get_meeting_minutes** | Notes via linked page / event body — partial | `CalendarEventNotesReader` + page text | Tool design only if page linked |
| **create/update/cancel calendar** | CalendarEndpoints | Approval + REST | Phase 3 |
| **search_decisions** | **No standalone Decision entity** | — | **Future** — governance metadata only (ADR-054) |
| **get_knowledge_relationships** | `GET /api/v1/content/{id}/relationships` | Direct REST | Phase 4 |
| **create_knowledge_relation** | `POST …/relationships` | Approval | Phase 4 |
| **get_expired/stale knowledge** | `GET /api/v1/admin/knowledge-maintenance` (admin) | REST for admins | Phase 4 GovernanceAgent profile |
| **get_knowledge_gaps** | **Not implemented** | — | Document as future / composite |
| **review_page_quality** | Partial: AI label suggestions, maintenance scanner | Compose existing | Phase 4 composite |
| **get_knowledge_owners** | Governance on page DTO / `PUT …/governance` | `GET /content/{id}` fields | Phase 4 read |
| **search/get/create Jira** | `IntegrationsModule` — lookup, connectors, page jira-links | Existing integration APIs | Phase 4; verify each route |
| **get_templar_analytics** | `TemplarReportContextProvider` **stub** (“not available”) | — | **Not appropriate** until Templar context ships |
| **get_page_linked_issues** | Page issue link APIs | Direct REST | Phase 4 |
| **Composite business tools** | — | Orchestrate services via multiple REST calls | Phase 5 + approval |
| **Admin MCP tools** | `/ai/index`, `/health/status`, admin routes | PAT + administrator checks | Phase 6; off by default |

## Classification legend

- **Fully available:** REST + permissions exist; MCP = adapter.
- **Partially available:** Needs composition, approval layer, or AI toggle.
- **Not available:** No domain/API — document only.
- **Not appropriate for MCP:** Server-to-server only (Templar inbound key), or stubbed integration.

## Blocking / deferred decisions

| Topic | Status | Recommendation |
|-------|--------|----------------|
| MCP OAuth (remote clients) | Not implemented | Phase 1 **PAT**; add OAuth metadata + auth code flow in Identity (new ADR addendum) before public ChatGPT-style remote registration |
| PAT logical scopes | PAT has no scopes today | Phase 1: enforce via Raavi permissions on each REST call; optional `AllowedMcpProfiles` on PAT row later |
| `/mcp` on tenant host | No Kestrel route yet | Phase 1: **Node HTTP** + IIS reverse proxy; optional in-process later |
| Write approval | Not implemented | Phase 2 `Raavi.Mcp` module + Approval Center UI |

## Conclusion

**No blocking issue for Phase 1 read-only knowledge MCP.** Proceed with `mcp/` package calling `/api/v1` with PAT. Do not start write tools until approval persistence exists.