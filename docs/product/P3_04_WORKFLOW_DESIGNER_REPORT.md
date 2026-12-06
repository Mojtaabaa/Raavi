# P3.04 — Workflow designer UX

**Status:** complete (2026-12-06) for scoped designer/diagnostics  
**Roadmap:** `MASTER_ROADMAP_EKOS.md` P3.04

## Delivered

| Area | Detail |
|------|--------|
| Condition editors | Content type, task enums, page custom fields (P2.03c) |
| Designer layout | Split form + live **canvas** preview (`WorkflowFlow` horizontal) |
| Action catalog | In-editor reference for all four action types + webhook admin hint |
| Run diagnostics | Localized outcomes; `errorHelp` for skip reasons and webhook failures; save errors via `ErrorHelp` |
| i18n | en + fa; `workflowRunMessage.test.ts` |

## Explicitly out of scope (future)

- Drag-and-drop graph editor (nodes on infinite canvas)
- Per-workflow cron schedules (Phase 10 backlog)
- New action types beyond AddLabel / Notify / CallWebhook / RequestApproval

## Verification

```text
cd backend && dotnet test Raavi.slnx --filter FullyQualifiedName~WorkflowTests
cd frontend && npm run build && npm test -- --run tests/workflows.test.ts tests/workflowRunMessage.test.ts tests/locales.test.ts
```