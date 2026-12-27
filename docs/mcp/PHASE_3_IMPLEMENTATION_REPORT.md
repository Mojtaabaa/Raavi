# Phase 3a — Implementation report (2026-11-28)

## Summary

MCP **Phase 3a** adds read-only **Tasks** and **Calendar** tools on top of existing `/api/v1` endpoints. The **ProjectManager** profile exposes these eleven tools; knowledge wiki write tools remain on **KnowledgeEditor** only. No new backend code, migrations, or agent-operation types.

**Live MCP E2E:** not executed (no sandbox credentials in CI).

---

## 1. Implemented

| Area | Detail |
|------|--------|
| Tasks MCP | `search_tasks`, `get_task`, `get_my_tasks`, `get_task_subtasks`, `get_task_dependencies`, `get_task_time_entries`, `get_task_workload` |
| Calendar MCP | `get_calendar_events`, `get_my_schedule`, `get_meeting_details`, `check_availability` |
| Profiles | `TASK_READ_TOOLS`, `CALENDAR_READ_TOOLS`; `ProjectManager` = task + calendar reads |
| Server | `createMcpServer` registers task/calendar modules; updated gateway instructions |

---

## 2. Deferred (Phase 3b)

Task/calendar **writes** (create, update, assign, time log, events) via ADR-061 agent operations — not in this slice.

---

## 3. Tests executed

| Suite | Result |
|-------|--------|
| `cd mcp && npm test` | **21/21 pass** |

---

## 4. Usage

```bash
cd mcp
RAAVI_BASE_URL=https://<tenant-host> RAAVI_PAT=<token> RAAVI_MCP_PROFILE=ProjectManager npm start
```

Tenant must have **Tasks** and **Calendar** features enabled for the corresponding API calls.

---

## 5. Files (principal)

- `mcp/src/tasks/tools.ts`
- `mcp/src/calendar/tools.ts`
- `mcp/src/profiles.ts`, `create-server.ts`
- `mcp/src/tasks-calendar.test.ts`, `profiles.test.ts`
- `docs/mcp/TOOL_CATALOG.md`, `IMPLEMENTATION_ROADMAP.md`